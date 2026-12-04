import 'package:flutter/material.dart';

import '../app/theme.dart';
import 'buttons.dart';
import 'hero_band.dart';

/// A screen with an iOS-style large title that shrinks into the bar on scroll, pull to refresh, and an optional
/// main action pinned above the tab bar / home indicator. Since 01/12 (direction 3) the title sits on the navy
/// header band, with the data-driven [summary] line under it; the band ends with rounded corners.
class LargeTitlePage extends StatelessWidget {
  const LargeTitlePage({
    super.key,
    required this.title,
    required this.slivers,
    this.summary,
    this.actions = const [],
    this.onRefresh,
    this.bottom,
    this.leading,
  });

  final String title;
  final List<Widget> slivers;

  /// The finding under the title (rule M2 / web U5), shown on the band; null while the data loads.
  final String? summary;
  final List<Widget> actions;
  final Future<void> Function()? onRefresh;

  /// Pinned at the bottom, e.g. the screen's one [PrimaryButton].
  final Widget? bottom;
  final Widget? leading;

  static const _expanded = 116.0;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final top = MediaQuery.paddingOf(context).top;
    Widget scroll = CustomScrollView(
      physics: const AlwaysScrollableScrollPhysics(parent: BouncingScrollPhysics()),
      slivers: [
        SliverAppBar(
          pinned: true,
          expandedHeight: _expanded,
          leading: leading,
          actions: [...actions, const SizedBox(width: Space.xs)],
          backgroundColor: c.hero,
          foregroundColor: c.heroInk,
          surfaceTintColor: Colors.transparent,
          centerTitle: false,
          // The large title shrinks into the bar as the page scrolls (rule M2).
          flexibleSpace: FlexibleSpaceBar(
            title: Text(
              title,
              style: TextStyle(color: c.heroInk, fontSize: 20, fontWeight: FontWeight.w700, letterSpacing: -0.3),
            ),
            titlePadding: EdgeInsetsDirectional.only(start: leading == null ? Space.gutter + Space.xs : 56, bottom: 14),
            expandedTitleScale: 1.5,
            background: const HeroBackdrop(glow: true),
          ),
        ),
        SliverToBoxAdapter(
          child: HeroBand(
            gridShift: top + _expanded,
            glow: false,
            padding: EdgeInsets.fromLTRB(Space.gutter + Space.xs, 0, Space.gutter, summary == null ? Space.l : Space.xl),
            child: SizedBox(
              width: double.infinity,
              child: summary == null
                  ? null
                  : Text(summary!, style: context.text.bodyMedium?.copyWith(color: c.heroMuted)),
            ),
          ),
        ),
        const SliverToBoxAdapter(child: SizedBox(height: Space.l)),
        ...slivers,
        // On a tab screen the bottom padding includes the floating tab bar (extendBody in the tab shell).
        SliverToBoxAdapter(child: SizedBox(height: Space.xxl + MediaQuery.paddingOf(context).bottom)),
      ],
    );
    if (onRefresh != null) {
      scroll = RefreshIndicator(onRefresh: onRefresh!, color: c.accent, edgeOffset: top + _expanded, child: scroll);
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

/// A tab screen with its own header instead of a large title (A+ homes): pull to refresh, room at the end for the
/// floating tab bar. Since 01/12 (direction 3) the [header] sits on the navy band and the first block of [children]
/// overlaps the band's rounded bottom a little.
class HeaderPage extends StatelessWidget {
  const HeaderPage({super.key, required this.header, required this.children, this.onRefresh});

  /// On the band: greeting / date, the summary line, the main action. Text defaults to the light hero colour.
  final List<Widget> header;

  /// The blocks of the page, top to bottom; each brings its own horizontal padding.
  final List<Widget> children;
  final Future<void> Function()? onRefresh;

  /// How far the first block rides up over the band.
  static const overlap = 22.0;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final top = MediaQuery.paddingOf(context).top;
    Widget scroll = CustomScrollView(
      physics: const AlwaysScrollableScrollPhysics(parent: BouncingScrollPhysics()),
      slivers: [
        // The status bar strip stays navy while the page scrolls under it.
        SliverAppBar(
          pinned: true,
          toolbarHeight: 0,
          collapsedHeight: 0,
          backgroundColor: c.hero,
          surfaceTintColor: Colors.transparent,
        ),
        SliverToBoxAdapter(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              HeroBand(
                gridShift: top,
                padding: const EdgeInsets.fromLTRB(Space.gutter, Space.m, Space.gutter, Space.xl + overlap),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: header),
              ),
              Transform.translate(
                offset: const Offset(0, -overlap),
                child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: children),
              ),
            ],
          ),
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
