/// The 5 roles of the API (enum strings in snake_case). This app serves only [customer] and [technician].
enum Role {
  customer,
  staff,
  technician,
  manager,
  admin;

  static Role parse(String value) => Role.values.firstWhere((r) => r.name == value, orElse: () => Role.customer);

  bool get servedByMobile => this == Role.customer || this == Role.technician;

  String get label => switch (this) {
        Role.customer => 'Customer',
        Role.staff => 'Facility staff',
        Role.technician => 'Technician',
        Role.manager => 'Facility manager',
        Role.admin => 'Administrator',
      };
}

/// GET /api/auth/me (CurrentUserResponse).
class CurrentUser {
  const CurrentUser({
    required this.id,
    required this.username,
    required this.email,
    required this.fullName,
    required this.role,
    required this.mustChangePassword,
    required this.lastLoginAt,
  });

  final int id;
  final String username;
  final String? email;
  final String fullName;
  final Role role;
  final bool mustChangePassword;
  final String? lastLoginAt;

  factory CurrentUser.fromJson(Map<String, dynamic> j) => CurrentUser(
        id: (j['id'] as num).toInt(),
        username: j['username'] as String,
        email: j['email'] as String?,
        fullName: j['fullName'] as String,
        role: Role.parse(j['role'] as String),
        mustChangePassword: j['mustChangePassword'] as bool? ?? false,
        lastLoginAt: j['lastLoginAt'] as String?,
      );
}

/// POST /api/auth/login and /change-password (LoginResponse).
class LoginResult {
  const LoginResult(this.accessToken, this.user);

  final String accessToken;
  final CurrentUser user;

  factory LoginResult.fromJson(Map<String, dynamic> j) =>
      LoginResult(j['accessToken'] as String, CurrentUser.fromJson(j['user'] as Map<String, dynamic>));
}
