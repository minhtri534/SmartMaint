import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

/// Keeps the JWT in the platform's secure store (Android Keystore) and a copy in memory for the request interceptor.
class TokenStorage {
  TokenStorage([FlutterSecureStorage? store]) : _store = store ?? const FlutterSecureStorage();

  static const _key = 'smartmaint.accessToken';
  final FlutterSecureStorage _store;
  String? _current;

  String? get current => _current;

  Future<String?> load() async {
    try {
      _current = await _store.read(key: _key);
    } catch (_) {
      _current = null; // unreadable store (e.g. after a backup restore): sign in again
    }
    return _current;
  }

  Future<void> save(String token) async {
    _current = token;
    try {
      await _store.write(key: _key, value: token);
    } catch (_) {
      // keep the in-memory token; the user signs in again next launch
    }
  }

  Future<void> clear() async {
    _current = null;
    try {
      await _store.delete(key: _key);
    } catch (_) {}
  }

  /// Small per-device preferences (e.g. when the notifications were last read). Not secret, but the same store keeps
  /// the app to one storage package.
  Future<String?> readPref(String key) async {
    try {
      return await _store.read(key: key);
    } catch (_) {
      return null;
    }
  }

  Future<void> writePref(String key, String value) async {
    try {
      await _store.write(key: key, value: value);
    } catch (_) {}
  }
}

final tokenStorageProvider = Provider<TokenStorage>((ref) => TokenStorage());
