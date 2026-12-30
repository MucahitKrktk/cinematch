import Flutter
import UIKit
import Vision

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
    if let registrar = engineBridge.pluginRegistry.registrar(forPlugin: "CineMatchPictures") {
      PictureFaces.register(messenger: registrar.messenger())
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

/// Finds the faces in a film still, so the app can centre it on them (`StillFocus` in Dart). Runs on the device only.
enum PictureFaces {
  /// One picture at a time: a row of cards asks for many at once.
  private static let queue = DispatchQueue(label: "cinematch.pictures", qos: .userInitiated)

  static func register(messenger: FlutterBinaryMessenger) {
    let channel = FlutterMethodChannel(name: "cinematch/pictures", binaryMessenger: messenger)
    channel.setMethodCallHandler { call, result in
      guard call.method == "faces", let picture = (call.arguments as? FlutterStandardTypedData)?.data else {
        result(FlutterMethodNotImplemented)
        return
      }
      queue.async {
        let found = faces(in: picture)
        DispatchQueue.main.async { result(found) }
      }
    }
  }

  /// Left, width and height of each face, as shares of the picture.
  private static func faces(in picture: Data) -> [Double] {
    let request = VNDetectFaceRectanglesRequest()
    #if targetEnvironment(simulator)
      request.usesCPUOnly = true  // The simulator has no Neural Engine.
    #endif
    try? VNImageRequestHandler(data: picture).perform([request])
    return (request.results ?? [])
      .filter { $0.confidence > 0.5 && $0.boundingBox.width > 0.02 }
      .flatMap { [Double($0.boundingBox.minX), Double($0.boundingBox.width), Double($0.boundingBox.height)] }
  }
}
