import 'package:flutter_secure_storage/flutter_secure_storage.dart';

/// Keeps the refresh token between launches. The access token is never stored; it lives in memory only.
abstract interface class RefreshTokenStore {
  Future<String?> read();
  Future<void> write(String token);
  Future<void> clear();
}

/// iOS Keychain (available after the first unlock, this device only) / Android Keystore-backed storage.
class SecureRefreshTokenStore implements RefreshTokenStore {
  static const _key = 'cinematch.refresh_token';
  static const _storage = FlutterSecureStorage(iOptions: IOSOptions(accessibility: KeychainAccessibility.first_unlock_this_device));

  @override
  Future<String?> read() => _storage.read(key: _key);

  @override
  Future<void> write(String token) => _storage.write(key: _key, value: token);

  @override
  Future<void> clear() => _storage.delete(key: _key);
}

/// For tests and previews: forgets everything with the process.
class MemoryRefreshTokenStore implements RefreshTokenStore {
  MemoryRefreshTokenStore([this.token]);
  String? token;

  @override
  Future<String?> read() async => token;

  @override
  Future<void> write(String token) async => this.token = token;

  @override
  Future<void> clear() async => token = null;
}
