import 'package:dio/dio.dart';

/// Normalised error for UI code, same as the web's ApiError: switch on [code] ("auth.invalid_credentials"...), never on
/// the message text. [fieldErrors] maps camelCase field names to messages (code "validation.failed").
class ApiError implements Exception {
  const ApiError(this.status, this.code, this.message, [this.fieldErrors = const {}]);

  final int status;
  final String code;
  final String message;
  final Map<String, List<String>> fieldErrors;

  /// The first server message for a form field, if any.
  String? field(String name) {
    final list = fieldErrors[name];
    return list == null || list.isEmpty ? null : list.first;
  }

  static ApiError from(Object error) {
    if (error is ApiError) return error;
    if (error is DioException) {
      final data = error.response?.data;
      if (data is Map && data['code'] is String) {
        final errors = <String, List<String>>{};
        final raw = data['errors'];
        if (raw is Map) {
          raw.forEach((k, v) {
            if (v is List) errors['$k'] = v.map((e) => '$e').toList();
          });
        }
        return ApiError(
          (data['status'] as num?)?.toInt() ?? error.response?.statusCode ?? 0,
          data['code'] as String,
          (data['detail'] ?? data['title'] ?? 'Request failed') as String,
          errors,
        );
      }
      if (error.response == null) {
        return const ApiError(0, 'network.unreachable', 'Cannot reach the server. Check your connection.');
      }
      return ApiError(error.response!.statusCode ?? 0, 'http.unknown', error.message ?? 'Request failed');
    }
    return const ApiError(0, 'client.unknown', 'Something went wrong.');
  }

  @override
  String toString() => message;
}
