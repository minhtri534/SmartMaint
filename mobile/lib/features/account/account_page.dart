import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../app/theme.dart';
import '../../shared/app_icons.dart';
import '../../core/env.dart';
import '../../core/format.dart';
import '../../shared/blocks.dart';
import '../../shared/page.dart';
import '../../shared/product_mark.dart';
import '../auth/auth_controller.dart';

/// The signed-in account: who I am, change password, sign out (the web keeps these in the sidebar's account menu).
class AccountPage extends ConsumerWidget {
  const AccountPage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final user = ref.watch(currentUserProvider);
    final c = context.colors;
    return LargeTitlePage(
      title: 'Account',
      slivers: [
        SliverList.list(
          children: [
            Section(
              children: [
                Padding(
                  padding: const EdgeInsets.all(Space.l),
                  child: Row(
                    children: [
                      CircleAvatar(
                        radius: 26,
                        backgroundColor: c.accentSoft,
                        child: Text(
                          user.fullName.trim().isEmpty ? '?' : user.fullName.trim().split(' ').last[0].toUpperCase(),
                          style: context.text.titleLarge?.copyWith(color: c.accentInk),
                        ),
                      ),
                      const SizedBox(width: Space.m),
                      Expanded(
                        child: Column(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Text(user.fullName, style: context.text.titleMedium),
                            Text(user.role.label, style: context.text.bodySmall),
                          ],
                        ),
                      ),
                    ],
                  ),
                ),
                InfoRow(label: 'E-mail', value: user.email ?? '—'),
                InfoRow(label: 'Username', value: user.username),
                InfoRow(label: 'Last sign-in', value: Fmt.dateTime(user.lastLoginAt)),
              ],
            ),
            Section(
              children: [
                ListTile(
                  leading: const AppIcon(AppIcons.lock),
                  title: const Text('Change password'),
                  trailing: AppIcon(AppIcons.next, size: 20, color: c.faint),
                  onTap: () => context.push('/account/password'),
                ),
                ListTile(
                  leading: AppIcon(AppIcons.signOut, color: c.negative),
                  title: Text('Sign out', style: TextStyle(color: c.negative)),
                  onTap: () async {
                    final ok = await showDialog<bool>(
                      context: context,
                      builder: (ctx) => AlertDialog(
                        title: const Text('Sign out?'),
                        content: const Text('You need your e-mail and password to sign in again.'),
                        actions: [
                          TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('Cancel')),
                          TextButton(onPressed: () => Navigator.pop(ctx, true), child: const Text('Sign out')),
                        ],
                      ),
                    );
                    if (ok == true) await ref.read(authProvider.notifier).signOut();
                  },
                ),
              ],
            ),
            Padding(
              padding: const EdgeInsets.all(Space.xl),
              child: Column(
                children: [
                  const ProductMark(size: 28),
                  const SizedBox(height: Space.s),
                  Text('SmartMaint mobile', style: context.text.labelMedium),
                  Text(Uri.parse(Env.apiBaseUrl).host, style: context.text.labelSmall),
                ],
              ),
            ),
          ],
        ),
      ],
    );
  }
}

/// Shown while the stored session is checked.
class SplashPage extends StatelessWidget {
  const SplashPage({super.key});

  @override
  Widget build(BuildContext context) =>
      const Scaffold(body: Center(child: ProductMark(size: 56)));
}

/// Unknown links.
class NotFoundPage extends StatelessWidget {
  const NotFoundPage({super.key});

  @override
  Widget build(BuildContext context) => Scaffold(
        appBar: AppBar(),
        body: ListView(
          children: [
            const SizedBox(height: Space.xl),
            EmptyBlock(
              'This page does not exist.',
              action: TextButton(onPressed: () => context.go('/'), child: const Text('Go to my home')),
            ),
          ],
        ),
      );
}
