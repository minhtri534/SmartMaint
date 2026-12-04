import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../app/theme.dart';
import '../../shared/app_icons.dart';
import '../../core/api_client.dart';
import '../../core/format.dart';
import '../../core/token_storage.dart';
import '../../shared/blocks.dart';
import '../../shared/page.dart';
import '../auth/auth_controller.dart';
import '../cases/cases_api.dart';

/// ERD: Notifications(UserID, Details, TimeSent) + the case it is about (NotificationResponse.caseId). No read flag.
class AppNotification {
  AppNotification.fromJson(Map<String, dynamic> j)
      : id = (j['id'] as num).toInt(),
        details = j['details'] as String,
        sentAt = j['sentAt'] as String,
        caseId = (j['caseId'] as num?)?.toInt();

  final int id;
  final String details;
  final String sentAt;

  /// The case to open, from the API (BM02 SR-18): no longer read out of the text, which also names other codes.
  final int? caseId;
}

/// GET /api/notifications — the caller's own, last 90 days, newest first. New ones arrive over the realtime socket
/// (01/12, app/realtime_bridge.dart refreshes this); a slow re-read stays as a safety net if the socket cannot connect.
final notificationsProvider = FutureProvider<List<AppNotification>>((ref) async {
  // Read again when another account signs in (same fix as casesProvider, 01/12).
  ref.watch(authProvider.select((s) => s.user?.id));
  final timer = Timer(const Duration(minutes: 5), ref.invalidateSelf);
  ref.onDispose(timer.cancel);
  return ref.watch(apiClientProvider).get(
        '/notifications',
        query: {'page': 1, 'pageSize': 50},
        parse: (d) => ((d as Map)['items'] as List).cast<Map<String, dynamic>>().map(AppNotification.fromJson).toList(),
      );
});

/// "New since you last read them": the time of the newest notification read on this phone (like the web, per device),
/// kept per account so two people sharing a phone do not mark each other's alerts as read.
class SeenAt extends Notifier<String> {
  late String _key;

  @override
  String build() {
    final user = ref.watch(authProvider.select((s) => s.user?.id));
    _key = 'smartmaint.notificationsSeenAt.${user ?? 0}';
    ref.read(tokenStorageProvider).readPref(_key).then((v) {
      if (v != null && v.compareTo(state) > 0) state = v;
    });
    return '';
  }

  void markSeen(String latest) {
    if (latest.compareTo(state) <= 0) return;
    state = latest;
    ref.read(tokenStorageProvider).writePref(_key, latest);
  }
}

final seenAtProvider = NotifierProvider<SeenAt, String>(SeenAt.new);

/// How many notifications are new (the tab badge).
final unreadCountProvider = Provider<int>((ref) {
  final list = ref.watch(notificationsProvider).value ?? const [];
  final seen = ref.watch(seenAtProvider);
  return list.where((n) => n.sentAt.compareTo(seen) > 0).length;
});

class NotificationsPage extends ConsumerWidget {
  const NotificationsPage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final list = ref.watch(notificationsProvider);
    final seen = ref.watch(seenAtProvider);
    final unread = ref.watch(unreadCountProvider);
    final items = list.value ?? const <AppNotification>[];
    final colors = context.colors;

    return LargeTitlePage(
      title: 'Notifications',
      summary: list.value == null
          ? null
          : (unread == 0 ? 'Nothing new. The last 90 days are kept.' : '$unread new since you last read them.'),
      onRefresh: () async {
        ref.invalidate(casesProvider);
        ref.invalidate(notificationsProvider);
        await ref.read(notificationsProvider.future);
      },
      actions: [
        if (unread > 0)
          TextButton(
            onPressed: () => ref.read(seenAtProvider.notifier).markSeen(items.first.sentAt),
            style: TextButton.styleFrom(foregroundColor: colors.heroInk),
            child: const Text('Mark all read'),
          ),
      ],
      slivers: [
        SliverList.list(
          children: [
            if (list.isLoading && list.value == null)
              const LoadingBlock(rows: 4)
            else if (list.hasError && list.value == null)
              ErrorBlock(message: '${list.error}', onRetry: () => ref.invalidate(notificationsProvider))
            else if (items.isEmpty)
              const EmptyBlock('No notifications yet. Changes to your cases show here.')
            else
              Section(
                children: [
                  for (final n in items)
                    InkWell(
                      onTap: n.caseId == null
                          ? null
                          : () {
                              ref.read(seenAtProvider.notifier).markSeen(items.first.sentAt);
                              context.push('/cases/${n.caseId}');
                            },
                      child: Padding(
                        padding: const EdgeInsets.fromLTRB(Space.l, Space.m, Space.s, Space.m),
                        child: Row(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Padding(
                              padding: const EdgeInsets.only(top: 6, right: Space.m),
                              child: Container(
                                width: 8,
                                height: 8,
                                decoration: BoxDecoration(
                                  shape: BoxShape.circle,
                                  color: n.sentAt.compareTo(seen) > 0 ? colors.accent : Colors.transparent,
                                ),
                              ),
                            ),
                            Expanded(
                              child: Column(
                                crossAxisAlignment: CrossAxisAlignment.start,
                                children: [
                                  Text(n.details, style: context.text.bodyMedium),
                                  const SizedBox(height: 2),
                                  Text(Fmt.relative(n.sentAt), style: context.text.bodySmall),
                                ],
                              ),
                            ),
                            if (n.caseId != null) AppIcon(AppIcons.next, size: 20, color: colors.faint),
                          ],
                        ),
                      ),
                    ),
                ],
              ),
          ],
        ),
      ],
    );
  }
}
