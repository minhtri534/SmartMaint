import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:smartmaint_mobile/core/api_client.dart';
import 'package:smartmaint_mobile/core/api_error.dart';
import 'package:smartmaint_mobile/core/token_storage.dart';

/// Answers 502 (the sleeping host's proxy) [asleep] times, then 200.
class _Host implements HttpClientAdapter {
  _Host(this.asleep, {this.body = 'Bad Gateway', this.type = 'text/plain'});

  final int asleep;
  final String body;
  final String type;
  int calls = 0;

  @override
  Future<ResponseBody> fetch(RequestOptions options, Stream<Uint8List>? requestStream, Future<void>? cancelFuture) async {
    calls++;
    return calls <= asleep
        ? ResponseBody.fromString(body, 502, headers: {'content-type': [type]})
        : ResponseBody.fromString('{"ok":true}', 200, headers: {'content-type': ['application/json']});
  }

  @override
  void close({bool force = false}) {}
}

ApiClient _client(_Host host, {Duration maxWait = const Duration(seconds: 5)}) {
  final client = ApiClient(TokenStorage(), wakeRetryEvery: const Duration(milliseconds: 5), wakeMaxWait: maxWait);
  client.dio.httpClientAdapter = host;
  return client;
}

bool _ok(dynamic d) => (d as Map)['ok'] as bool;

void main() {
  group('A sleeping API host', () {
    test('Normal: a read and the sign-in are repeated until the host answers', () async {
      final read = _Host(3);
      expect(await _client(read).get('/cases', parse: _ok), isTrue);
      expect(read.calls, 4);

      final signIn = _Host(2);
      expect(await _client(signIn).post('/auth/login', parse: _ok), isTrue);
      expect(signIn.calls, 3);
    });

    test('Abnormal: another write is never sent twice', () async {
      final host = _Host(1);
      await expectLater(
        _client(host).post('/cases', parse: _ok),
        throwsA(isA<ApiError>().having((e) => e.status, 'status', 502)),
      );
      expect(host.calls, 1);
    });

    test('Abnormal: a 502 of the API itself (it has a code) is shown at once', () async {
      final host = _Host(1, body: '{"status":502,"code":"ai.failed","title":"No answer"}', type: 'application/json');
      await expectLater(
        _client(host).get('/cases', parse: _ok),
        throwsA(isA<ApiError>().having((e) => e.code, 'code', 'ai.failed')),
      );
      expect(host.calls, 1);
    });

    test('Boundary: with no wait left the error is shown after the first try', () async {
      final host = _Host(1);
      await expectLater(_client(host, maxWait: Duration.zero).get('/cases', parse: _ok), throwsA(isA<ApiError>()));
      expect(host.calls, 1);
    });
  });
}
