import 'dart:async';
import 'dart:convert';

import 'package:web_socket_channel/web_socket_channel.dart';

import 'env.dart';

/*
 * The realtime WebSocket (01/12, backend Common/Realtime), same as the web's lib/realtime.ts:
 *   - connects to <API>/api/realtime?access_token=<JWT>;
 *   - the server only pushes small JSON messages {type, data}: "notification", "case.changed",
 *     "asset_change.changed", "session.ended" (and "hello" / "pong");
 *   - sends "ping" every 25 s so proxies keep the socket open;
 *   - reconnects by itself after a drop, waiting 1, 2, 5, 10, then 30 s.
 * Screens never use this directly: app/realtime_bridge.dart turns messages into provider refreshes.
 */

class RealtimeMessage {
  const RealtimeMessage(this.type, this.data);

  final String type;
  final Map<String, dynamic> data;

  static RealtimeMessage? parse(Object? raw) {
    try {
      final json = jsonDecode('$raw');
      if (json is! Map || json['type'] is! String) return null;
      final data = json['data'];
      return RealtimeMessage(json['type'] as String, data is Map ? data.cast<String, dynamic>() : const {});
    } on FormatException {
      return null;
    }
  }
}

/// `ws(s)://<API>/api/realtime?access_token=...`
Uri realtimeUri(String token) {
  final base = Uri.parse(Env.apiBaseUrl);
  return base.replace(
    scheme: base.scheme == 'https' ? 'wss' : 'ws',
    path: '/api/realtime',
    queryParameters: {'access_token': token},
  );
}

class RealtimeClient {
  RealtimeClient({required this.token, required this.onMessage, this.onOpen});

  /// Read again before each (re)connect, so a new token (after a password change) is used; null = stop.
  final String? Function() token;
  final void Function(RealtimeMessage message) onMessage;

  /// Called on every successful (re)connect; true = after a drop, so the app may have missed changes.
  final void Function(bool again)? onOpen;

  static const _retryDelays = [1, 2, 5, 10, 30];
  static const _pingEvery = Duration(seconds: 25);

  WebSocketChannel? _channel;
  StreamSubscription<dynamic>? _subscription;
  Timer? _ping;
  Timer? _retry;
  int _attempts = 0;
  bool _connectedBefore = false;
  bool _stopped = false;

  Future<void> start() async {
    final t = token();
    if (t == null || _stopped) return;
    final channel = WebSocketChannel.connect(realtimeUri(t));
    _channel = channel;
    try {
      await channel.ready;
    } catch (_) {
      _scheduleRetry();
      return;
    }
    if (_stopped) {
      await channel.sink.close();
      return;
    }
    _attempts = 0;
    onOpen?.call(_connectedBefore);
    _connectedBefore = true;
    _ping = Timer.periodic(_pingEvery, (_) => channel.sink.add('ping'));
    _subscription = channel.stream.listen(
      (raw) {
        final message = RealtimeMessage.parse(raw);
        if (message != null) onMessage(message);
      },
      onDone: _scheduleRetry,
      onError: (_) => _scheduleRetry(),
      cancelOnError: true,
    );
  }

  void _scheduleRetry() {
    _ping?.cancel();
    _subscription?.cancel();
    _subscription = null;
    if (_stopped || (_retry?.isActive ?? false)) return;
    final delay = _retryDelays[_attempts.clamp(0, _retryDelays.length - 1)];
    _attempts++;
    _retry = Timer(Duration(seconds: delay), start);
  }

  Future<void> stop() async {
    _stopped = true;
    _ping?.cancel();
    _retry?.cancel();
    await _subscription?.cancel();
    await _channel?.sink.close();
  }
}
