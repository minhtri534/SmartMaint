import 'package:flutter_test/flutter_test.dart';
import 'package:smartmaint_mobile/core/realtime.dart';

void main() {
  group('RealtimeMessage.parse', () {
    test('Normal: reads the type and the data', () {
      final m = RealtimeMessage.parse('{"type":"case.changed","data":{"id":7,"code":"CS-000007","status":"in_progress"}}');
      expect(m?.type, 'case.changed');
      expect(m?.data['id'], 7);
      expect(m?.data['status'], 'in_progress');
    });

    test('Abnormal: text that is not a message is ignored', () {
      expect(RealtimeMessage.parse('pong'), isNull);
      expect(RealtimeMessage.parse('{"data":{}}'), isNull);
    });

    test('Boundary: a message without data gets an empty map', () {
      final m = RealtimeMessage.parse('{"type":"pong","data":null}');
      expect(m?.type, 'pong');
      expect(m?.data, isEmpty);
    });
  });

  test('realtimeUri: the API address with ws(s), the path and the token', () {
    final uri = realtimeUri('abc');
    expect(uri.scheme, anyOf('ws', 'wss'));
    expect(uri.path, '/api/realtime');
    expect(uri.queryParameters['access_token'], 'abc');
  });
}
