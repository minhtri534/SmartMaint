import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../features/account/account_page.dart';
import '../features/assistant/assistant_page.dart';
import '../features/auth/auth_controller.dart';
import '../features/auth/auth_models.dart';
import '../features/auth/login_page.dart';
import '../features/cases/case_models.dart';
import '../features/cases/cases_api.dart';
import '../features/cases/pages/case_detail_page.dart';
import '../features/cases/pages/my_requests_page.dart';
import '../features/cases/pages/new_request_page.dart';
import '../features/cases/pages/work_orders_page.dart';
import '../features/home/customer_home_page.dart';
import '../features/home/technician_home_page.dart';
import '../features/notifications/notifications.dart';
import '../features/qr/scan_page.dart';
import '../shared/app_icons.dart';
import '../shared/floating_tab_bar.dart';

/*
 * Every screen of the app (the web's app/router.tsx + paths.ts). Tabs = the role's top-level screens (iOS tab bar:
 * few tabs, they navigate and never act). Screens opened from a tab (a case, the request form, the scanner) cover the
 * tab bar. Role access matches the API's [AuthorizeRoles]; the server still checks everything.
 */

class _Tab {
  const _Tab(this.path, this.label, this.glyph, this.page);
  final String path;
  final String label;
  final Glyph glyph;
  final Widget Function(GoRouterState state) page;
}

int _tabParam(GoRouterState s) => int.tryParse(s.uri.queryParameters['tab'] ?? '') ?? 0;

List<_Tab> _tabsFor(Role role) => [
      if (role == Role.customer) ...[
        _Tab('/', 'Home', AppIcons.home, (_) => const CustomerHomePage()),
        _Tab(
          '/requests',
          'Requests',
          AppIcons.requests,
          (s) => MyRequestsPage(key: ValueKey(s.uri.query), initialTab: _tabParam(s)),
        ),
      ] else ...[
        _Tab('/', 'Today', AppIcons.today, (_) => const TechnicianHomePage()),
        _Tab(
          '/jobs',
          'Jobs',
          AppIcons.jobs,
          (s) => WorkOrdersPage(key: ValueKey(s.uri.query), initialTab: _tabParam(s)),
        ),
      ],
      _Tab('/assistant', 'Assistant', AppIcons.assistant, (_) => const AssistantPage()),
      _Tab('/notifications', 'Alerts', AppIcons.alerts, (_) => const NotificationsPage()),
      _Tab('/account', 'Account', AppIcons.account, (_) => const AccountPage()),
    ];

final _rootKey = GlobalKey<NavigatorState>();

final routerProvider = Provider<GoRouter>((ref) {
  // Rebuilt only when who is signed in changes (sign in / out, role, the forced password change).
  final auth = ref.watch(authProvider.select((s) => (s.status, s.user?.role, s.user?.mustChangePassword)));
  final (status, role, mustChange) = auth;
  final tabs = _tabsFor(role ?? Role.customer);

  return GoRouter(
    navigatorKey: _rootKey,
    initialLocation: '/',
    errorBuilder: (_, _) => const NotFoundPage(),
    redirect: (context, state) {
      final at = state.matchedLocation;
      if (status == AuthStatus.loading) return at == '/splash' ? null : '/splash';
      if (status == AuthStatus.signedOut) return at == '/login' ? null : '/login';
      if (mustChange == true) return at == '/change-password' ? null : '/change-password';
      if (at == '/login' || at == '/splash' || at == '/change-password') return '/';
      // Role-only screens (W4): a technician has no request form, a customer no work orders.
      if (role == Role.technician && at.startsWith('/requests')) return '/';
      if (role == Role.customer && at.startsWith('/jobs')) return '/';
      return null;
    },
    routes: [
      GoRoute(path: '/splash', builder: (_, _) => const SplashPage()),
      GoRoute(path: '/login', builder: (_, _) => const LoginPage()),
      GoRoute(path: '/change-password', builder: (_, _) => const ChangePasswordPage(forced: true)),
      StatefulShellRoute.indexedStack(
        builder: (context, state, shell) => _TabShell(shell: shell, tabs: tabs),
        branches: [
          for (final t in tabs)
            StatefulShellBranch(
              routes: [GoRoute(path: t.path, builder: (_, s) => t.page(s))],
            ),
        ],
      ),
      GoRoute(
        parentNavigatorKey: _rootKey,
        path: '/cases/:id',
        builder: (_, s) => CaseDetailPage(id: int.tryParse(s.pathParameters['id'] ?? '') ?? 0),
      ),
      GoRoute(
        parentNavigatorKey: _rootKey,
        path: '/requests/new',
        builder: (_, s) {
          int? q(String k) => int.tryParse(s.uri.queryParameters[k] ?? '');
          return NewRequestPage(fromId: q('from'), roomId: q('roomId'), assetId: q('assetId'));
        },
      ),
      GoRoute(
        parentNavigatorKey: _rootKey,
        path: '/scan',
        builder: (_, s) => ScanPage(pickOnly: s.uri.queryParameters['pick'] == '1'),
      ),
      GoRoute(
        parentNavigatorKey: _rootKey,
        path: '/account/password',
        builder: (_, _) => const ChangePasswordPage(),
      ),
    ],
  );
});

/// The floating tab bar (A+ 01/12). Alerts carries the count of new notifications, Jobs the count of new jobs that
/// wait for the technician's answer. The content runs under the bar (extendBody); tab screens leave room for it
/// through MediaQuery's bottom padding.
class _TabShell extends ConsumerWidget {
  const _TabShell({required this.shell, required this.tabs});
  final StatefulNavigationShell shell;
  final List<_Tab> tabs;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final unread = ref.watch(unreadCountProvider);
    final newJobs = tabs.any((t) => t.path == '/jobs') ? ref.watch(_newJobsProvider) : 0;
    return Scaffold(
      extendBody: true,
      body: shell,
      bottomNavigationBar: FloatingTabBar(
        current: shell.currentIndex,
        // Tapping the open tab again goes back to its first screen (iOS).
        onSelect: (i) => shell.goBranch(i, initialLocation: i == shell.currentIndex),
        items: [
          for (final t in tabs)
            TabItem(
              label: t.label,
              glyph: t.glyph,
              badge: switch (t.path) {
                '/notifications' => unread,
                '/jobs' => newJobs,
                _ => 0,
              },
            ),
        ],
      ),
    );
  }
}

/// Jobs given to the signed-in technician that still wait for Accept / Decline (meeting 07/11: "approved" or reopened).
final _newJobsProvider = Provider<int>((ref) {
  final me = ref.watch(currentUserProvider).id;
  final cases = ref.watch(casesProvider).value ?? const <CaseSummary>[];
  return cases
      .where((c) => c.technician?.id == me && (c.status == CaseStatus.approved || c.status == CaseStatus.reopened))
      .length;
});
