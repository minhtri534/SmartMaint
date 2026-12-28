import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import 'api_error.dart';
import 'env.dart';
import 'token_storage.dart';

/// The single HTTP client (the web's lib/api-client.ts). Feature code calls functions in `features/<f>/*_api.dart`, which
/// use this instance. Every error comes out as [ApiError].
class ApiClient {
  ApiClient(this._tokens)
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

  /// Called when the API rejects the token (expired / invalid). The auth controller sets it and signs the user out.
  void Function(String code) onSessionExpired = (_) {};

  Future<T> get<T>(String path, {Map<String, dynamic>? query, required T Function(dynamic) parse}) =>
      _run(() => dio.get<dynamic>(path, queryParameters: query), parse);

  Future<T> post<T>(String path, {Object? body, Duration? timeout, required T Function(dynamic) parse}) => _run(
        () => dio.post<dynamic>(
          path,
          data: body,
          options: timeout == null ? null : Options(receiveTimeout: timeout),
        ),
        parse,
      );

  Future<T> put<T>(String path, {Object? body, required T Function(dynamic) parse}) =>
      _run(() => dio.put<dynamic>(path, data: body), parse);

  Future<T> _run<T>(Future<Response<dynamic>> Function() call, T Function(dynamic) parse) async {
    try {
      final response = await call();
      return parse(response.data);
    } on DioException catch (e) {
      throw e.error is ApiError ? e.error as ApiError : ApiError.from(e);
    }
  }
}

final apiClientProvider = Provider<ApiClient>((ref) => ApiClient(ref.watch(tokenStorageProvider)));
