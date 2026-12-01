import 'package:flutter/material.dart';

import '../app/theme.dart';
import 'buttons.dart';

/// A screen with an iOS-style large title that shrinks into the bar on scroll, pull to refresh, and an optional
/// main action pinned above the tab bar / home indicator.
class LargeTitlePage extends StatelessWidget {
  const LargeTitlePage({
    super.key,
    required this.title,
    required this.slivers,
    this.actions = const [],
    this.onRefresh,
    this.bottom,
    this.leading,
  });

  final String title;
  final List<Widget> slivers;
  final List<Widget> actions;
  final Future<void> Function()? onRefresh;

  /// Pinned at the bottom, e.g. the screen's one [PrimaryButton].
  final Widget? bottom;
  final Widget? leading;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    Widget scroll = CustomScrollView(
      physics: const AlwaysScrollableScrollPhysics(parent: BouncingScrollPhysics()),
      slivers: [
        SliverAppBar.large(
          title: Text(title),
          leading: leading,
          actions: [...actions, const SizedBox(width: Space.xs)],
          backgroundColor: c.frame,
          surfaceTintColor: Colors.transparent,
          centerTitle: false,
          expandedHeight: 116,
        ),
        ...slivers,
        // On a tab screen the bottom padding includes the floating tab bar (extendBody in the tab shell).
        SliverToBoxAdapter(child: SizedBox(height: Space.xxl + MediaQuery.paddingOf(context).bottom)),
      ],
    );
    if (onRefresh != null) {
      scroll = RefreshIndicator(onRefresh: onRefresh!, color: c.accent, edgeOffset: 116, child: scroll);
    }
    return Scaffold(
      body: scroll,
      bottomNavigationBar: bottom == null ? null : BottomBar(child: bottom!),
    );
  }
}

/// A bar pinned at the bottom of a screen that holds its main action, above the keyboard and the home indicator.
class BottomBar extends StatelessWidget {
  const BottomBar({super.key, required this.child});
  final Widget child;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return Container(
      decoration: BoxDecoration(color: c.surface, border: Border(top: BorderSide(color: c.border))),
      padding: EdgeInsets.fromLTRB(
        Space.gutter,
        Space.m,
        Space.gutter,
        Space.m + MediaQuery.paddingOf(context).bottom,
      ),
      child: child,
    );
  }
}

/// Opens a bottom sheet (iOS: one sheet at a time, grabber, swipe down to close, an explicit way out).
/// The content scrolls and moves above the keyboard.
Future<T?> showAppSheet<T>(
  BuildContext context, {
  required String title,
  String? description,
  required Widget Function(BuildContext sheetContext) builder,
}) {
  return showModalBottomSheet<T>(
    context: context,
    isScrollControlled: true,
    useSafeArea: true,
    builder: (sheetContext) => Padding(
      padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(sheetContext).bottom),
      child: ConstrainedBox(
        constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(sheetContext).height * 0.92),
        child: SingleChildScrollView(
          padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.l),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            mainAxisSize: MainAxisSize.min,
            children: [
              Text(title, style: sheetContext.text.titleLarge),
              if (description != null) ...[
                const SizedBox(height: Space.xs),
                Text(description, style: sheetContext.text.bodyMedium?.copyWith(color: sheetContext.colors.muted)),
              ],
              const SizedBox(height: Space.l),
              builder(sheetContext),
            ],
          ),
        ),
      ),
    ),
  );
}

/// The two buttons at the end of a sheet: Back (text) and the sheet's one main action.
class SheetActions extends StatelessWidget {
  const SheetActions({super.key, required this.label, required this.onPressed, this.loading = false, this.error});

  final String label;
  final VoidCallback? onPressed;
  final bool loading;
  final String? error;

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (error != null)
          Padding(
            padding: const EdgeInsets.only(bottom: Space.m),
            child: Text(error!, style: context.text.bodyMedium?.copyWith(color: context.colors.negative)),
          ),
        const SizedBox(height: Space.s),
        PrimaryButton(label: label, onPressed: onPressed, loading: loading),
        const SizedBox(height: Space.xs),
        TextButton(onPressed: () => Navigator.of(context).pop(), child: const Text('Back')),
      ],
    );
  }
}

/// Spacing between form fields.
const fieldGap = SizedBox(height: Space.l);

void showToast(BuildContext context, String message) {
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(message)));
}

/// A tab screen with its own header instead of a large title (A+ homes): pull to refresh, the status bar keeps the
/// page colour, room at the end for the floating tab bar.
class HeaderPage extends StatelessWidget {
  const HeaderPage({super.key, required this.children, this.onRefresh});

  /// The blocks of the page, top to bottom; each brings its own horizontal padding.
  final List<Widget> children;
  final Future<void> Function()? onRefresh;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    Widget scroll = CustomScrollView(
      physics: const AlwaysScrollableScrollPhysics(parent: BouncingScrollPhysics()),
      slivers: [
        SliverAppBar(
          pinned: true,
          toolbarHeight: 0,
          collapsedHeight: 0,
          backgroundColor: c.frame,
          surfaceTintColor: Colors.transparent,
        ),
        SliverPadding(
          padding: const EdgeInsets.only(top: Space.m),
          sliver: SliverList.list(children: children),
        ),
        SliverToBoxAdapter(child: SizedBox(height: Space.xl + MediaQuery.paddingOf(context).bottom)),
      ],
    );
    if (onRefresh != null) {
      scroll = RefreshIndicator(
        onRefresh: onRefresh!,
        color: c.accent,
        edgeOffset: MediaQuery.paddingOf(context).top,
        child: scroll,
      );
    }
    return Scaffold(body: scroll);
  }
}
