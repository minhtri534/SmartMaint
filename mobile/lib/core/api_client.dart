import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'api_error.dart';
import 'env.dart';
import 'token_storage.dart';

/// The single HTTP client (the web's lib/api-client.ts). Feature code calls functions in `features/<f>/*_api.dart`, which
/// use this instance. Every error comes out as [ApiError].
class ApiClient {
  ApiClient(this._tokens, {this.wakeRetryEvery = const Duration(seconds: 4), this.wakeMaxWait = const Duration(seconds: 75)})
      : dio = Dio(
          BaseOptions(
            baseUrl: '${Env.apiBaseUrl}/api',
            connectTimeout: const Duration(seconds: 20),
            // The free API host sleeps when nobody uses it and needs up to a minute to wake up.
            receiveTimeout: const Duration(seconds: 90),
            headers: {'Content-Type': 'application/json'},
          ),
        ) {
    dio.interceptors.add(
      InterceptorsWrapper(
        onRequest: (options, handler) {
          final token = _tokens.current;
          if (token != null) options.headers['Authorization'] = 'Bearer $token';
          handler.next(options);
        },
        onError: (e, handler) {
          final error = ApiError.from(e);
          if (error.status == 401 && error.code != 'auth.invalid_credentials') onSessionExpired(error.code);
          handler.reject(DioException(requestOptions: e.requestOptions, error: error, response: e.response));
        },
      ),
    );
  }

  final TokenStorage _tokens;
  final Dio dio;

  /// The free API host sleeps after 15 minutes without a request. While it wakes up (32 to 45 seconds) its proxy answers
  /// 502 at once, so a request that is safe to repeat is sent again until the API answers or this wait is over.
  final Duration wakeRetryEvery;
  final Duration wakeMaxWait;

  /// Called when the API rejects the token (expired / invalid). The auth controller sets it and signs the user out.
  void Function(String code) onSessionExpired = (_) {};

  Future<T> get<T>(String path, {Map<String, dynamic>? query, required T Function(dynamic) parse}) =>
      _run(() => dio.get<dynamic>(path, queryParameters: query), parse, repeatable: true);

  Future<T> post<T>(String path, {Object? body, Duration? timeout, required T Function(dynamic) parse}) => _run(
        () => dio.post<dynamic>(
          path,
          data: body,
          options: timeout == null ? null : Options(receiveTimeout: timeout),
        ),
        parse,
        repeatable: path == '/auth/login',
      );

  Future<T> put<T>(String path, {Object? body, required T Function(dynamic) parse}) =>
      _run(() => dio.put<dynamic>(path, data: body), parse);

  Future<T> _run<T>(
    Future<Response<dynamic>> Function() call,
    T Function(dynamic) parse, {
    bool repeatable = false,
  }) async {
    final waited = Stopwatch()..start();
    while (true) {
      try {
        final response = await call();
        return parse(response.data);
      } on DioException catch (e) {
        final error = e.error is ApiError ? e.error as ApiError : ApiError.from(e);
        // "http.unknown" = not an answer of the API itself (those carry a code), so it came from the host's proxy.
        final asleep = error.status == 502 && error.code == 'http.unknown';
        if (!repeatable || !asleep || waited.elapsed >= wakeMaxWait) throw error;
      }
      await Future<void>.delayed(wakeRetryEvery);
    }
  }
}

final apiClientProvider = Provider<ApiClient>((ref) => ApiClient(ref.watch(tokenStorageProvider)));
