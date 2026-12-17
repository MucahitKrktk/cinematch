import Flutter
import UIKit

@main
@objc class AppDelegate: FlutterAppDelegate, FlutterImplicitEngineDelegate {
  override func application(
    _ application: UIApplication,
    didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]?
  ) -> Bool {
    return super.application(application, didFinishLaunchingWithOptions: launchOptions)
  }

  func didInitializeImplicitFlutterEngine(_ engineBridge: FlutterImplicitEngineBridge) {
    GeneratedPluginRegistrant.register(with: engineBridge.pluginRegistry)
    if let registrar = engineBridge.pluginRegistry.registrar(forPlugin: "CineMatchAccessibility") {
      AccessibilityPreferences.register(messenger: registrar.messenger())
    }
  }
}

/// Exposes iOS accessibility settings that Flutter does not report itself (Reduce Transparency).
/// Flutter already reports Reduce Motion, Bold Text and Increase Contrast through MediaQuery.
final class AccessibilityPreferences: NSObject {
  private static var shared: AccessibilityPreferences?
  private let channel: FlutterMethodChannel

  private init(messenger: FlutterBinaryMessenger) {
    channel = FlutterMethodChannel(name: "cinematch/accessibility", binaryMessenger: messenger)
    super.init()
    channel.setMethodCallHandler { call, result in
      switch call.method {
      case "reduceTransparency":
        result(UIAccessibility.isReduceTransparencyEnabled)
      default:
        result(FlutterMethodNotImplemented)
      }
    }
    NotificationCenter.default.addObserver(
      self,
      selector: #selector(reduceTransparencyChanged),
      name: UIAccessibility.reduceTransparencyStatusDidChangeNotification,
      object: nil
    )
  }

  static func register(messenger: FlutterBinaryMessenger) {
    shared = AccessibilityPreferences(messenger: messenger)
  }

  @objc private func reduceTransparencyChanged() {
    channel.invokeMethod("reduceTransparencyChanged", arguments: UIAccessibility.isReduceTransparencyEnabled)
  }
}
