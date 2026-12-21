import Flutter
import UIKit

class SceneDelegate: FlutterSceneDelegate {
  override func scene(
    _ scene: UIScene,
    willConnectTo session: UISceneSession,
    options connectionOptions: UIScene.ConnectionOptions
  ) {
    super.scene(scene, willConnectTo: session, options: connectionOptions)
    if let controller = window?.rootViewController as? FlutterViewController {
      coverUntilFirstFrame(controller)
    }
  }

  /// iOS drops the launch screen before Flutter's first frame is on the display, which showed as a black flash.
  /// The same screen stays on top until then; the Flutter side starts with an identical one (lib/app/launch.dart).
  private func coverUntilFirstFrame(_ controller: FlutterViewController) {
    guard
      let cover = UIStoryboard(name: "LaunchScreen", bundle: nil).instantiateInitialViewController()?.view,
      let flutterView = controller.view
    else { return }
    cover.frame = flutterView.bounds
    cover.autoresizingMask = [.flexibleWidth, .flexibleHeight]
    cover.isUserInteractionEnabled = false
    cover.accessibilityElementsHidden = true
    flutterView.addSubview(cover)

    controller.setFlutterViewDidRenderCallback {
      // "Rendered" comes a few display frames before the picture is shown.
      UIView.animate(withDuration: 0.15, delay: 0.25, options: []) {
        cover.alpha = 0
      } completion: { _ in
        cover.removeFromSuperview()
      }
    }
  }
}
