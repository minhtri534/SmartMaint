import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:intl/date_symbol_data_local.dart';

import 'app/realtime_bridge.dart';
import 'app/router.dart';
import 'app/theme.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await initializeDateFormatting('en_GB');
  // No automatic retry: a failed request shows its error block with a Retry button (web rule U9).
  runApp(ProviderScope(retry: (_, _) => null, child: const SmartMaintApp()));
}

class SmartMaintApp extends ConsumerWidget {
  const SmartMaintApp({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    // Opens the realtime socket while someone is signed in (and closes it on sign-out).
    ref.watch(realtimeBridgeProvider);
    return MaterialApp.router(
      title: 'SmartMaint',
      debugShowCheckedModeBanner: false,
      theme: buildTheme(Brightness.light),
      darkTheme: buildTheme(Brightness.dark),
      themeMode: ThemeMode.system,
      routerConfig: ref.watch(routerProvider),
    );
  }
}
