import Foundation
import Network
import UIKit
import Combine
import Darwin

/// TCP server (PC connects to the iPhone) + UDP discovery responder.
final class BridgeServer: ObservableObject {
    static let tcpPort: UInt16 = 47832
    static let udpPort: UInt16 = 47831

    @Published var pin: String = ""
    @Published var pcConnected: Bool = false
    @Published var pcName: String = ""
    @Published var lastKey: String = "—"
    @Published var keyCount: Int = 0
    @Published var statusText: String = "PC からの接続を待っています…"
    @Published var localAddressText: String = ""

    private var tcpListener: NWListener?
    private var udpListener: NWListener?
    private var activeConnection: NWConnection?
    private var authed: Bool = false
    private let queue = DispatchQueue(label: "BlueTurnBridge.network")
    private var started = false
    private let deviceName: String = UIDevice.current.name

    init() {
        self.pin = BridgeServer.makePIN()
        refreshLocalAddresses()
    }

    static func makePIN() -> String {
        return String(format: "%04d", Int.random(in: 0...9999))
    }

    /// Called once when the UI appears.
    func start() {
        if started { return }
        started = true
        startUDP()
        startTCP()
        triggerLocalNetworkPermission()
    }

    /// Sending one small UDP packet to the local broadcast address makes iOS show the
    /// "Local Network" permission prompt as soon as the app opens, instead of waiting for
    /// the PC's first connection attempt (which would time out while the prompt is shown).
    private func triggerLocalNetworkPermission() {
        let params = NWParameters.udp
        params.allowLocalEndpointReuse = true
        let conn = NWConnection(host: NWEndpoint.Host("255.255.255.255"),
                                port: NWEndpoint.Port(rawValue: BridgeServer.udpPort)!,
                                using: params)
        conn.start(queue: queue)
        let data = Data("BLUETURN_HELLO_V1".utf8)
        conn.send(content: data, completion: .contentProcessed({ _ in
            conn.cancel()
        }))
    }

    // MARK: - Local IP address (shown for manual connection on the PC)

    func refreshLocalAddresses() {
        var addresses: [String] = []
        var ifaddr: UnsafeMutablePointer<ifaddrs>?
        if getifaddrs(&ifaddr) == 0, let first = ifaddr {
            var ptr: UnsafeMutablePointer<ifaddrs>? = first
            while let current = ptr {
                let flags = Int32(current.pointee.ifa_flags)
                if (flags & IFF_UP) != 0 && (flags & IFF_LOOPBACK) == 0,
                   let addr = current.pointee.ifa_addr,
                   addr.pointee.sa_family == UInt8(AF_INET) {
                    var host = [CChar](repeating: 0, count: Int(NI_MAXHOST))
                    let result = getnameinfo(addr, socklen_t(addr.pointee.sa_len),
                                             &host, socklen_t(host.count),
                                             nil, 0, NI_NUMERICHOST)
                    if result == 0 {
                        let s = String(cString: host)
                        if !addresses.contains(s) {
                            addresses.append(s)
                        }
                    }
                }
                ptr = current.pointee.ifa_next
            }
            freeifaddrs(ifaddr)
        }
        let text = addresses.joined(separator: " / ")
        if Thread.isMainThread {
            localAddressText = text
        } else {
            DispatchQueue.main.async {
                self.localAddressText = text
            }
        }
    }

    // MARK: - Helpers

    private func onMain(_ block: @escaping () -> Void) {
        if Thread.isMainThread {
            block()
        } else {
            DispatchQueue.main.async(execute: block)
        }
    }

    private func sendJSON(_ obj: [String: Any], on conn: NWConnection) {
        guard var data = try? JSONSerialization.data(withJSONObject: obj, options: []) else { return }
        data.append(0x0A)
        conn.send(content: data, completion: .contentProcessed({ _ in }))
    }

    static func keyName(_ usage: Int) -> String {
        switch usage {
        case 0x4F: return "→"
        case 0x50: return "←"
        case 0x51: return "↓"
        case 0x52: return "↑"
        case 0x4B: return "PageUp"
        case 0x4E: return "PageDown"
        default: return String(format: "HID 0x%02X", usage)
        }
    }

    // MARK: - Key events (called from the key capture view on the main thread)

    func sendKey(usage: Int, down: Bool) {
        if down {
            lastKey = BridgeServer.keyName(usage)
            keyCount += 1
        }
        queue.async { [weak self] in
            guard let self = self, self.authed, let conn = self.activeConnection else { return }
            self.sendJSON(["type": "key", "usage": usage, "down": down], on: conn)
        }
    }

    // MARK: - UDP discovery responder

    private func startUDP() {
        do {
            let params = NWParameters.udp
            params.allowLocalEndpointReuse = true
            let port = NWEndpoint.Port(rawValue: BridgeServer.udpPort)!
            let listener = try NWListener(using: params, on: port)
            listener.newConnectionHandler = { [weak self] conn in
                guard let self = self else {
                    conn.cancel()
                    return
                }
                conn.start(queue: self.queue)
                self.receiveDiscovery(on: conn)
            }
            listener.stateUpdateHandler = { _ in }
            listener.start(queue: queue)
            self.udpListener = listener
        } catch {
            // Manual IP entry on the PC still works even if UDP discovery fails.
        }
    }

    private func receiveDiscovery(on conn: NWConnection) {
        // Capture conn strongly so the connection stays alive until the reply is sent.
        conn.receive(minimumIncompleteLength: 1, maximumLength: 1024) { [weak self, conn] data, _, _, _ in
            guard let self = self,
                  let data = data,
                  let text = String(data: data, encoding: .utf8),
                  text.contains("BLUETURN_DISCOVER_V1") else {
                conn.cancel()
                return
            }
            let reply = "BLUETURN_IPHONE_V1 \(BridgeServer.tcpPort) \(self.deviceName)"
            conn.send(content: Data(reply.utf8), completion: .contentProcessed({ _ in
                conn.cancel()
            }))
        }
    }

    // MARK: - TCP server (PC connects here)

    private func startTCP() {
        do {
            let params = NWParameters.tcp
            params.allowLocalEndpointReuse = true
            let port = NWEndpoint.Port(rawValue: BridgeServer.tcpPort)!
            let listener = try NWListener(using: params, on: port)
            listener.newConnectionHandler = { [weak self] conn in
                self?.accept(conn)
            }
            listener.stateUpdateHandler = { [weak self] state in
                if case .failed(let error) = state {
                    self?.onMain {
                        self?.statusText = "TCP 待受エラー: \(error.localizedDescription)"
                    }
                }
            }
            listener.start(queue: queue)
            self.tcpListener = listener
        } catch {
            statusText = "TCP 待受を開始できません: \(error.localizedDescription)"
        }
    }

    private func accept(_ conn: NWConnection) {
        if let old = activeConnection {
            activeConnection = nil
            authed = false
            old.cancel()
        }
        activeConnection = conn
        authed = false

        conn.stateUpdateHandler = { [weak self, weak conn] state in
            guard let self = self, let conn = conn, let active = self.activeConnection, active === conn else { return }
            switch state {
            case .ready:
                self.onMain { self.statusText = "PC からの認証を待っています…" }
                self.receiveLoop(on: conn, buffer: Data())
            case .failed(_), .cancelled:
                self.handleDisconnect(conn)
            default:
                break
            }
        }
        conn.start(queue: queue)
    }

    private func receiveLoop(on conn: NWConnection, buffer: Data) {
        conn.receive(minimumIncompleteLength: 1, maximumLength: 4096) { [weak self] data, _, isComplete, error in
            guard let self = self, let active = self.activeConnection, active === conn else { return }
            var buf = buffer
            if let data = data, !data.isEmpty {
                buf.append(data)
            }
            while let nl = buf.firstIndex(of: 0x0A) {
                let lineData = buf.subdata(in: buf.startIndex..<nl)
                buf = buf.subdata(in: buf.index(after: nl)..<buf.endIndex)
                self.handleLine(lineData, on: conn)
            }
            if isComplete || error != nil {
                self.handleDisconnect(conn)
            } else {
                self.receiveLoop(on: conn, buffer: buf)
            }
        }
    }

    private func handleLine(_ data: Data, on conn: NWConnection) {
        guard let obj = try? JSONSerialization.jsonObject(with: data, options: []),
              let dict = obj as? [String: Any],
              let type = dict["type"] as? String else { return }

        if type == "hello" {
            let given = dict["pin"] as? String ?? ""
            let pc = dict["name"] as? String ?? "PC"
            if given == pin {
                authed = true
                onMain {
                    self.pcConnected = true
                    self.pcName = pc
                    self.statusText = "PC に接続済み: \(pc)"
                }
                sendJSON(["type": "ok"], on: conn)
            } else {
                sendJSON(["type": "error", "reason": "bad_pin"], on: conn)
                onMain { self.statusText = "PIN が違う PC からの接続を拒否しました" }
                conn.cancel()
            }
        }
    }

    private func handleDisconnect(_ conn: NWConnection) {
        guard let active = activeConnection, active === conn else { return }
        activeConnection = nil
        authed = false
        conn.cancel()
        onMain {
            if self.pcConnected {
                self.statusText = "PC との接続が切れました（PC 側で再接続してください）"
            } else {
                self.statusText = "PC からの接続を待っています…"
            }
            self.pcConnected = false
            self.pcName = ""
        }
    }
}
