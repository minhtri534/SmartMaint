import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/api_client.dart';
import '../../core/api_error.dart';
import '../../core/token_storage.dart';
import 'auth_models.dart';

/// One function per endpoint of AuthController.
class AuthApi {
  const AuthApi(this._api);
  final ApiClient _api;

  /// POST /api/auth/login — [login] is the e-mail address (out-of-scope item 24, 01/12: e-mail only).
  Future<LoginResult> login(String login, String password) => _api.post(
        '/auth/login',
        body: {'login': login, 'password': password},
        parse: (d) => LoginResult.fromJson(d as Map<String, dynamic>),
      );

  /// GET /api/auth/me
  Future<CurrentUser> me() => _api.get('/auth/me', parse: (d) => CurrentUser.fromJson(d as Map<String, dynamic>));

  /// POST /api/auth/change-password — returns a new token.
  Future<LoginResult> changePassword(String current, String next) => _api.post(
        '/auth/change-password',
        body: {'currentPassword': current, 'newPassword': next},
        parse: (d) => LoginResult.fromJson(d as Map<String, dynamic>),
      );
}

final authApiProvider = Provider<AuthApi>((ref) => AuthApi(ref.watch(apiClientProvider)));

enum AuthStatus { loading, signedOut, signedIn }

class AuthState {
  const AuthState(this.status, {this.user, this.notice});

  final AuthStatus status;
  final CurrentUser? user;

  /// One sentence for the sign-in screen, e.g. why the user was signed out.
  final String? notice;
}

/// Who is signed in. The router listens to it: signed out → Login, must change password → Change password.
class AuthController extends Notifier<AuthState> {
  @override
  AuthState build() {
    ref.read(apiClientProvider).onSessionExpired = _expired;
    Future.microtask(_restore);
    return const AuthState(AuthStatus.loading);
  }

  TokenStorage get _tokens => ref.read(tokenStorageProvider);
  AuthApi get _api => ref.read(authApiProvider);

  Future<void> _restore() async {
    final token = await _tokens.load();
    if (token == null) {
      state = const AuthState(AuthStatus.signedOut);
      return;
    }
    try {
      state = _signedIn(await _api.me());
    } on ApiError catch (e) {
      await _tokens.clear();
      state = AuthState(
        AuthStatus.signedOut,
        notice: e.status == 0 ? 'Cannot reach the server. Sign in again when you are online.' : null,
      );
    }
  }

  /// Throws [ApiError] (auth.invalid_credentials, auth.locked...) for the form to show.
  Future<void> signIn(String login, String password) async {
    final result = await _api.login(login.trim(), password);
    if (!result.user.role.servedByMobile) {
      throw const ApiError(
        403,
        'mobile.role_not_supported',
        'This app is for customers and technicians. Please use the SmartMaint website.',
      );
    }
    await _tokens.save(result.accessToken);
    state = _signedIn(result.user);
  }

  Future<void> changePassword(String current, String next) async {
    final result = await _api.changePassword(current, next);
    await _tokens.save(result.accessToken);
    state = _signedIn(result.user);
  }

  Future<void> signOut({String? notice}) async {
    await _tokens.clear();
    state = AuthState(AuthStatus.signedOut, notice: notice);
  }

  AuthState _signedIn(CurrentUser user) {
    if (!user.role.servedByMobile) {
      _tokens.clear();
      return const AuthState(
        AuthStatus.signedOut,
        notice: 'This app is for customers and technicians. Please use the SmartMaint website.',
      );
    }
    return AuthState(AuthStatus.signedIn, user: user);
  }

  void _expired(String code) {
    if (state.status != AuthStatus.signedIn) return;
    // Security step 5 (04/12): why the API refused the token.
    signOut(
      notice: switch (code) {
        'auth.account_deactivated' => 'This account has been deactivated. Please contact the Administrator.',
        'auth.password_reset' => 'The Administrator reset your password. Sign in with the temporary password you were given.',
        'auth.password_changed' => 'The password of this account was changed. Sign in with the new password.',
        _ => 'Your session has ended. Please sign in again.',
      },
    );
  }
}

final authProvider = NotifierProvider<AuthController, AuthState>(AuthController.new);

/// The signed-in user; only read it on screens behind the sign-in.
final currentUserProvider = Provider<CurrentUser>((ref) => ref.watch(authProvider).user!);
