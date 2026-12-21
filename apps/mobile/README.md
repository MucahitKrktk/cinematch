# CineMatch mobile

Flutter app for iOS and Android. Turkish only; phones only (portrait).

## Run

```bash
flutter run --dart-define=DEMO=true                                        # sample data on the device
flutter run --dart-define=API_BASE_URL=http://localhost:5080/api/v1        # a local API, from the iOS Simulator
```

`lib/data/config.dart` lists every build-time setting.

## Release builds

A public release needs the https API and a contact address (shown in the legal texts):

```bash
flutter build ipa --release --dart-define=API_BASE_URL=https://DOMAIN/api/v1 --dart-define=CONTACT_EMAIL=ADDRESS
flutter build appbundle --release --dart-define=API_BASE_URL=https://DOMAIN/api/v1 --dart-define=CONTACT_EMAIL=ADDRESS
```

Raise `version` in `pubspec.yaml` for every upload.

**Android upload key** — create it once, keep it and its password outside the repository and backed up:

```bash
keytool -genkey -v -keystore ~/cinematch-upload.jks -keyalg RSA -keysize 2048 -validity 10000 -alias upload
```

Then write `android/key.properties` (gitignored). Without this file release builds are signed with the debug key, which Google Play refuses.

```properties
storeFile=/absolute/path/cinematch-upload.jks
storePassword=…
keyAlias=upload
keyPassword=…
```

**Before the first upload:** the application ids (`com.cinematch.cinematch_mobile` on Android, `com.cinematch.cinematchMobile` on iOS) cannot be changed afterwards.
`ios/Runner/PrivacyInfo.xcprivacy`, the privacy policy and the store questionnaires must say the same thing.
