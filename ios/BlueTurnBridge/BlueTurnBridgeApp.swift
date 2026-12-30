import SwiftUI

@main
struct BlueTurnBridgeApp: App {
    @StateObject private var server = BridgeServer()

    var body: some Scene {
        WindowGroup {
            ContentView()
                .environmentObject(server)
        }
    }
}
