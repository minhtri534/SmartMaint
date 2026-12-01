import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../core/realtime.dart';
import '../core/token_storage.dart';
import '../features/auth/auth_controller.dart';
import '../features/cases/cases_api.dart';
import '../features/notifications/notifications.dart';

/// Keeps the realtime socket open while someone is signed in (watched by SmartMaintApp) and turns each message into a
/// refresh of the providers it touches; the data itself always comes from the API (role checks stay on the server).
final realtimeBridgeProvider = Provider<void>((ref) {
  final userId = ref.watch(authProvider.select((s) => s.status == AuthStatus.signedIn ? s.user?.id : null));
  if (userId == null) return;

  void refreshAll() {
    ref.invalidate(notificationsProvider);
    ref.invalidate(casesProvider);
    ref.invalidate(caseDetailProvider);
  }

  final client = RealtimeClient(
    token: () => ref.read(tokenStorageProvider).current,
    onOpen: (again) {
      // After a drop the app may have missed messages.
      if (again) refreshAll();
    },
    onMessage: (message) {
      switch (message.type) {
        case 'notification':
          ref.invalidate(notificationsProvider);
        case 'case.changed':
          ref.invalidate(casesProvider);
          final id = (message.data['id'] as num?)?.toInt();
          if (id != null) ref.invalidate(caseDetailProvider(id));
        case 'session.ended':
          ref.read(authProvider.notifier).signOut(
                notice: message.data['reason'] == 'password_reset'
                    ? 'The administrator reset your password. Sign in with the temporary password you were given.'
                    : 'Your account was deactivated by the administrator.',
              );
        // "asset_change.changed" is for staff and managers (web only); "hello" / "pong" need nothing.
      }
    },
  );
  client.start();
  ref.onDispose(client.stop);
});
