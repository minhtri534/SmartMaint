/// Build-time settings. Change them with --dart-define, e.g.
///   flutter run --dart-define=API_BASE_URL=http://10.0.2.2:5080
/// (10.0.2.2 is the PC seen from the Android emulator; a phone on the same Wi-Fi uses the PC's LAN address.)
abstract final class Env {
  /// Base URL of the .NET API, without /api. Default: the live API on Railway.
  static const apiBaseUrl = String.fromEnvironment(
    'API_BASE_URL',
    defaultValue: 'https://api-production-8b407bf0.up.railway.app',
  );

  /// Base URL of the web app. A QR label holds `<webBaseUrl>/qr/assets/<id>`.
  static const webBaseUrl = String.fromEnvironment(
    'WEB_BASE_URL',
    defaultValue: 'https://smartmaint-one.vercel.app',
  );
}
