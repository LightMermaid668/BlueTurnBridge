import SwiftUI
import UIKit

/// UIView that becomes first responder and receives hardware keyboard events
/// (from the iRig BlueTurn paired with the iPhone) via UIResponder presses callbacks.
final class KeyCaptureUIView: UIView {
    var onKey: ((Int, Bool) -> Void)?

    // USB HID Keyboard/Keypad usages:
    // 0x4B PageUp, 0x4E PageDown, 0x4F Right, 0x50 Left, 0x51 Down, 0x52 Up
    private let handledUsages: Set<Int> = [0x4B, 0x4E, 0x4F, 0x50, 0x51, 0x52]
    private var observers: [NSObjectProtocol] = []

    override var canBecomeFirstResponder: Bool {
        return true
    }

    override func didMoveToWindow() {
        super.didMoveToWindow()
        if window != nil {
            grabFocus()
        }
    }

    /// Keep this view as the first responder so that hardware key presses always reach it
    /// (for example after a system alert such as the Local Network permission prompt closes).
    func grabFocus() {
        DispatchQueue.main.async { [weak self] in
            guard let self = self, self.window != nil, !self.isFirstResponder else { return }
            _ = self.becomeFirstResponder()
        }
    }

    func startObserving() {
        let center = NotificationCenter.default
        let names: [Notification.Name] = [
            UIApplication.didBecomeActiveNotification,
            UIApplication.willEnterForegroundNotification,
            UIScene.didActivateNotification
        ]
        for name in names {
            let token = center.addObserver(forName: name, object: nil, queue: .main) { [weak self] _ in
                self?.grabFocus()
            }
            observers.append(token)
        }
    }

    deinit {
        for token in observers {
            NotificationCenter.default.removeObserver(token)
        }
    }

    override func pressesBegan(_ presses: Set<UIPress>, with event: UIPressesEvent?) {
        var handled = false
        for press in presses {
            if let key = press.key {
                let code = Int(key.keyCode.rawValue)
                if handledUsages.contains(code) {
                    onKey?(code, true)
                    handled = true
                }
            }
        }
        if !handled {
            super.pressesBegan(presses, with: event)
        }
    }

    override func pressesEnded(_ presses: Set<UIPress>, with event: UIPressesEvent?) {
        var handled = false
        for press in presses {
            if let key = press.key {
                let code = Int(key.keyCode.rawValue)
                if handledUsages.contains(code) {
                    onKey?(code, false)
                    handled = true
                }
            }
        }
        if !handled {
            super.pressesEnded(presses, with: event)
        }
    }

    override func pressesCancelled(_ presses: Set<UIPress>, with event: UIPressesEvent?) {
        var handled = false
        for press in presses {
            if let key = press.key {
                let code = Int(key.keyCode.rawValue)
                if handledUsages.contains(code) {
                    onKey?(code, false)
                    handled = true
                }
            }
        }
        if !handled {
            super.pressesCancelled(presses, with: event)
        }
    }
}

struct KeyCaptureView: UIViewRepresentable {
    @EnvironmentObject var server: BridgeServer

    func makeUIView(context: Context) -> KeyCaptureUIView {
        let view = KeyCaptureUIView()
        view.backgroundColor = .clear
        view.onKey = { usage, down in
            self.server.sendKey(usage: usage, down: down)
        }
        view.startObserving()
        return view
    }

    func updateUIView(_ uiView: KeyCaptureUIView, context: Context) {
        uiView.onKey = { usage, down in
            self.server.sendKey(usage: usage, down: down)
        }
        uiView.grabFocus()
    }
}
