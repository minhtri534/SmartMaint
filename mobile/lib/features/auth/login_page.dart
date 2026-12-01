import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../app/theme.dart';
import '../../core/api_error.dart';
import '../../shared/app_icons.dart';
import '../../shared/blocks.dart';
import '../../shared/buttons.dart';
import '../../shared/motion.dart';
import '../../shared/page.dart';
import '../../shared/product_mark.dart';
import 'auth_controller.dart';

/// AUTH-01 Sign in with the e-mail address only (out-of-scope item 24, 01/12: the phone number is contact information,
/// it no longer signs in). No self sign-up: the administrator creates accounts.
class LoginPage extends ConsumerStatefulWidget {
  const LoginPage({super.key});

  @override
  ConsumerState<LoginPage> createState() => _LoginPageState();
}

class _LoginPageState extends ConsumerState<LoginPage> {
  final _login = TextEditingController();
  final _password = TextEditingController();
  bool _hide = true;
  bool _busy = false;
  String? _error;
  final Map<String, String> _errors = {};

  @override
  void dispose() {
    _login.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    _errors.clear();
    if (_login.text.trim().isEmpty) _errors['login'] = 'Enter your e-mail address.';
    if (_password.text.isEmpty) _errors['password'] = 'Enter your password.';
    setState(() => _error = null);
    if (_errors.isNotEmpty) return;
    setState(() => _busy = true);
    try {
      await ref.read(authProvider.notifier).signIn(_login.text, _password.text);
      TextInput.finishAutofillContext();
    } on ApiError catch (e) {
      HapticFeedback.heavyImpact();
      setState(() {
        _busy = false;
        _error = switch (e.code) {
          'auth.invalid_credentials' => 'The e-mail or the password is wrong.',
          _ => e.message,
        };
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final notice = ref.watch(authProvider).notice;
    final top = MediaQuery.paddingOf(context).top;
    final bottom = MediaQuery.paddingOf(context).bottom;
    // A+ 01/12: a dark blueprint block with the brand on top, the form on a white sheet that rises over it.
    return AnnotatedRegion<SystemUiOverlayStyle>(
      value: SystemUiOverlayStyle.light,
      child: Scaffold(
        backgroundColor: c.hero,
        body: LayoutBuilder(
          builder: (context, box) => SingleChildScrollView(
            child: ConstrainedBox(
              constraints: BoxConstraints(minHeight: box.maxHeight),
              child: IntrinsicHeight(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    _Hero(topInset: top),
                    Expanded(
                      child: Container(
                        decoration: BoxDecoration(
                          color: c.surface,
                          borderRadius: const BorderRadius.vertical(top: Radius.circular(Radii.hero)),
                        ),
                        padding: EdgeInsets.fromLTRB(Space.xl, Space.xl, Space.xl, Space.l + bottom),
                        child: Center(
                          child: ConstrainedBox(
                            constraints: const BoxConstraints(maxWidth: 420),
                            child: _form(context, c, notice),
                          ),
                        ),
                      ),
                    ),
                  ],
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }

  Widget _form(BuildContext context, AppColors c, String? notice) {
    return AutofillGroup(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    Text('Sign in', style: context.text.titleLarge?.copyWith(fontSize: 24)),
                    const SizedBox(height: Space.xs),
                    Text(
                      'Use the e-mail your building office gave you.',
                      style: context.text.bodyMedium?.copyWith(color: c.muted),
                    ),
                    const SizedBox(height: Space.xl),
                    if (notice != null && _error == null) ...[
                      Container(
                        padding: const EdgeInsets.all(Space.m),
                        decoration: BoxDecoration(color: c.pills[Tone.accent]!.bg, borderRadius: BorderRadius.circular(Radii.control)),
                        child: Text(notice, style: context.text.bodyMedium?.copyWith(color: c.pills[Tone.accent]!.ink)),
                      ),
                      const SizedBox(height: Space.l),
                    ],
                    if (_error != null) ...[
                      Container(
                        padding: const EdgeInsets.all(Space.m),
                        decoration: BoxDecoration(color: c.pills[Tone.negative]!.bg, borderRadius: BorderRadius.circular(Radii.control)),
                        child: Text(_error!, style: context.text.bodyMedium?.copyWith(color: c.pills[Tone.negative]!.ink)),
                      ),
                      const SizedBox(height: Space.l),
                    ],
                    TextField(
                      controller: _login,
                      keyboardType: TextInputType.emailAddress,
                      autocorrect: false,
                      textInputAction: TextInputAction.next,
                      autofillHints: const [AutofillHints.email, AutofillHints.username],
                      decoration: InputDecoration(
                        labelText: 'E-mail',
                        errorText: _errors['login'],
                        prefixIcon: Padding(padding: const EdgeInsets.all(14), child: AppIcon(AppIcons.mail, size: 20, color: c.muted)),
                      ),
                    ),
                    fieldGap,
                    TextField(
                      controller: _password,
                      obscureText: _hide,
                      textInputAction: TextInputAction.go,
                      autofillHints: const [AutofillHints.password],
                      onSubmitted: (_) => _submit(),
                      decoration: InputDecoration(
                        labelText: 'Password',
                        errorText: _errors['password'],
                        prefixIcon: Padding(padding: const EdgeInsets.all(14), child: AppIcon(AppIcons.lock, size: 20, color: c.muted)),
                        suffixIcon: IconButton(
                          tooltip: _hide ? 'Show password' : 'Hide password',
                          onPressed: () => setState(() => _hide = !_hide),
                          icon: AppIcon(_hide ? AppIcons.show : AppIcons.hide, size: 20, color: c.muted),
                        ),
                      ),
                    ),
                    const SizedBox(height: Space.xl),
                    PrimaryButton(label: 'Sign in', loading: _busy, onPressed: _submit),
                    const SizedBox(height: Space.xl),
                    const Spacer(),
                    Text(
                      'No account? Ask your building management. Forgot the password? The administrator can reset it.',
                      textAlign: TextAlign.center,
                      style: context.text.bodySmall,
                    ),
                  ],
                ),
    );
  }
}

/// The dark top of the sign-in screen: blueprint grid, a slow cyan glow, the logo and one line about the app.
class _Hero extends StatelessWidget {
  const _Hero({required this.topInset});
  final double topInset;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return SizedBox(
      height: 300 + topInset,
      child: Stack(
        clipBehavior: Clip.hardEdge,
        children: [
          Positioned.fill(child: CustomPaint(painter: _BlueprintGrid(c.heroLine))),
          const Positioned(right: -130, top: -70, child: GlowSpot()),
          Padding(
            padding: EdgeInsets.fromLTRB(Space.xl, topInset + Space.xl, Space.xl, Space.xxl),
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Row(
                  children: [
                    const ProductMark(size: 30, onDark: true),
                    const SizedBox(width: Space.m - 2),
                    Text(
                      'SmartMaint',
                      style: context.text.titleMedium?.copyWith(color: c.heroInk, fontWeight: FontWeight.w700, letterSpacing: -0.3),
                    ),
                  ],
                ),
                const Spacer(),
                Enter(
                  child: Text(
                    'Keep every floor\nrunning.',
                    style: context.text.displaySmall?.copyWith(color: c.heroInk, fontSize: 32, fontWeight: FontWeight.w800, letterSpacing: -0.9, height: 1.08),
                  ),
                ),
                const SizedBox(height: Space.s),
                Enter(
                  index: 2,
                  child: Text(
                    'Report a problem, follow the fix, rate the work.',
                    style: context.text.bodyMedium?.copyWith(color: c.heroMuted),
                  ),
                ),
              ],
            ),
          ),
        ],
      ),
    );
  }
}

/// Faint 24 px grid lines, like a building drawing (the web's "Bản vẽ" palette).
class _BlueprintGrid extends CustomPainter {
  _BlueprintGrid(this.color);
  final Color color;

  @override
  void paint(Canvas canvas, Size size) {
    final paint = Paint()
      ..color = color
      ..strokeWidth = 1;
    for (var x = 0.0; x < size.width; x += 24) {
      canvas.drawLine(Offset(x, 0), Offset(x, size.height), paint);
    }
    for (var y = 0.0; y < size.height; y += 24) {
      canvas.drawLine(Offset(0, y), Offset(size.width, y), paint);
    }
  }

  @override
  bool shouldRepaint(_BlueprintGrid old) => old.color != color;
}

/// AUTH-04 / COM-03 Change password; forced after the first sign-in (mustChangePassword).
class ChangePasswordPage extends ConsumerStatefulWidget {
  const ChangePasswordPage({super.key, this.forced = false});
  final bool forced;

  @override
  ConsumerState<ChangePasswordPage> createState() => _ChangePasswordPageState();
}

class _ChangePasswordPageState extends ConsumerState<ChangePasswordPage> {
  final _current = TextEditingController();
  final _next = TextEditingController();
  final _again = TextEditingController();
  bool _busy = false;
  String? _error;
  final Map<String, String> _errors = {};

  @override
  void dispose() {
    _current.dispose();
    _next.dispose();
    _again.dispose();
    super.dispose();
  }

  /// Same rule as the API (BR-18, Common/Validation/PasswordRules): 8–128 characters, an uppercase, a lowercase, a digit.
  static String? _rule(String v) {
    if (v.length < 8) return 'At least 8 characters.';
    if (v.length > 128) return 'At most 128 characters.';
    if (!RegExp(r'[A-Z]').hasMatch(v)) return 'Add an uppercase letter.';
    if (!RegExp(r'[a-z]').hasMatch(v)) return 'Add a lowercase letter.';
    if (!RegExp(r'[0-9]').hasMatch(v)) return 'Add a digit.';
    return null;
  }

  Future<void> _submit() async {
    _errors.clear();
    if (_current.text.isEmpty) _errors['current'] = 'Enter your current password.';
    final rule = _rule(_next.text);
    if (rule != null) _errors['next'] = rule;
    if (_again.text != _next.text) _errors['again'] = 'The two new passwords are not the same.';
    setState(() => _error = null);
    if (_errors.isNotEmpty) return;
    setState(() => _busy = true);
    try {
      await ref.read(authProvider.notifier).changePassword(_current.text, _next.text);
      if (!mounted) return;
      showToast(context, 'Password changed.');
      if (!widget.forced && Navigator.of(context).canPop()) Navigator.of(context).pop();
    } on ApiError catch (e) {
      setState(() {
        _busy = false;
        _error = e.message;
        final current = e.field('currentPassword');
        final next = e.field('newPassword');
        if (current != null) _errors['current'] = current;
        if (next != null) _errors['next'] = next;
      });
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      appBar: AppBar(
        title: const Text('Change password'),
        automaticallyImplyLeading: !widget.forced,
        actions: [
          if (widget.forced)
            TextButton(onPressed: () => ref.read(authProvider.notifier).signOut(), child: const Text('Sign out')),
        ],
      ),
      body: ListView(
        padding: const EdgeInsets.only(top: Space.s),
        children: [
          PageSummary(
            widget.forced
                ? 'Choose your own password before you start. The one you were given works only once.'
                : 'At least 8 characters, with an uppercase letter, a lowercase letter and a digit.',
          ),
          if (_error != null) InfoBanner(_error!, tone: BannerTone.danger),
          Section(
            padded: true,
            children: [
              TextField(
                controller: _current,
                obscureText: true,
                autofillHints: const [AutofillHints.password],
                decoration: InputDecoration(labelText: 'Current password', errorText: _errors['current']),
              ),
              fieldGap,
              TextField(
                controller: _next,
                obscureText: true,
                autofillHints: const [AutofillHints.newPassword],
                decoration: InputDecoration(labelText: 'New password', errorText: _errors['next']),
              ),
              fieldGap,
              TextField(
                controller: _again,
                obscureText: true,
                onSubmitted: (_) => _submit(),
                decoration: InputDecoration(labelText: 'New password again', errorText: _errors['again']),
              ),
            ],
          ),
        ],
      ),
      bottomNavigationBar: BottomBar(child: PrimaryButton(label: 'Change password', loading: _busy, onPressed: _submit)),
    );
  }
}
