import SwiftUI
import UIKit

struct ContentView: View {
    @EnvironmentObject var server: BridgeServer
    @Environment(\.scenePhase) private var scenePhase

    var body: some View {
        ZStack {
            KeyCaptureView()
                .ignoresSafeArea()

            VStack(spacing: 14) {
                Text("BlueTurn Bridge")
                    .font(.system(size: 30, weight: .bold))

                Text("iRig BlueTurn → iPhone → PC")
                    .font(.subheadline)
                    .foregroundColor(.secondary)

                VStack(spacing: 4) {
                    Text("PIN（PC アプリで入力）")
                        .font(.footnote)
                        .foregroundColor(.secondary)
                    Text(server.pin)
                        .font(.system(size: 48, weight: .bold, design: .monospaced))
                        .kerning(6)
                }
                .frame(maxWidth: .infinity)
                .padding(.vertical, 12)
                .background(Color(.secondarySystemBackground))
                .cornerRadius(16)

                HStack(spacing: 8) {
                    Circle()
                        .fill(server.pcConnected ? Color.green : Color.orange)
                        .frame(width: 10, height: 10)
                    Text(server.statusText)
                        .font(.subheadline)
                        .multilineTextAlignment(.center)
                }
                .padding(.horizontal, 4)

                HStack(spacing: 12) {
                    Text("最後のキー: \(server.lastKey)")
                        .font(.body)
                    Text("(\(server.keyCount) 回)")
                        .font(.footnote)
                        .foregroundColor(.secondary)
                }

                VStack(alignment: .leading, spacing: 6) {
                    Text("使い方")
                        .font(.footnote)
                        .bold()
                    Text("1. iRig BlueTurn を「設定 > Bluetooth」でペアリング")
                    Text("2. この画面を開いたままにする（自動ロックしません）")
                    Text("3. PC で BlueTurnBridge.exe を起動し、検索 → PIN 入力 → 接続")
                }
                .font(.footnote)
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(10)
                .background(Color(.tertiarySystemBackground))
                .cornerRadius(10)

                Text("iPhone の IP: \(server.localAddressText.isEmpty ? "取得中…" : server.localAddressText)  (ポート 47832)")
                    .font(.caption2)
                    .foregroundColor(.secondary)
                    .multilineTextAlignment(.center)
            }
            .padding(20)
        }
        .onAppear {
            UIApplication.shared.isIdleTimerDisabled = true
            server.start()
        }
        .onChange(of: scenePhase) { newPhase in
            if newPhase == .active {
                UIApplication.shared.isIdleTimerDisabled = true
                server.refreshLocalAddresses()
            }
        }
    }
}
