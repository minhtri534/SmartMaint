import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../app/theme.dart';
import 'app_icons.dart';

/// One tab of [FloatingTabBar].
class TabItem {
  const TabItem({required this.label, required this.glyph, this.badge = 0});
  final String label;
  final Glyph glyph;

  /// A count shown on the icon (new alerts, new jobs); 0 = none.
  final int badge;
}

/// The tab bar (A+ 01/12, rule M1): a navy pill floating above the content. The open tab is a white capsule with
/// its name; the others show only the icon (long-press shows the name, TalkBack reads every name and count).
/// Tabs only navigate. Place it as Scaffold.bottomNavigationBar with extendBody: true.
class FloatingTabBar extends StatelessWidget {
  const FloatingTabBar({super.key, required this.items, required this.current, required this.onSelect});

  final List<TabItem> items;
  final int current;
  final ValueChanged<int> onSelect;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final inset = MediaQuery.paddingOf(context).bottom;
    return Stack(
      children: [
        // The content fades out under the bar instead of being cut by it.
        Positioned.fill(
          child: IgnorePointer(
            child: DecoratedBox(
              decoration: BoxDecoration(
                gradient: LinearGradient(
                  begin: Alignment.topCenter,
                  end: Alignment.bottomCenter,
                  colors: [c.frame.withValues(alpha: 0), c.frame],
                  stops: const [0, 0.55],
                ),
              ),
            ),
          ),
        ),
        Padding(
          padding: EdgeInsets.fromLTRB(Space.gutter, 28, Space.gutter, 14 + inset),
          child: Container(
            height: 64,
            padding: const EdgeInsets.symmetric(horizontal: 9),
            decoration: BoxDecoration(
              color: c.bar,
              borderRadius: BorderRadius.circular(Radii.pill),
              boxShadow: [
                BoxShadow(color: c.bar.withValues(alpha: 0.45), blurRadius: 28, offset: const Offset(0, 14), spreadRadius: -12),
              ],
            ),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                for (var i = 0; i < items.length; i++)
                  _TabButton(
                    item: items[i],
                    active: i == current,
                    onTap: () {
                      HapticFeedback.selectionClick();
                      onSelect(i);
                    },
                  ),
              ],
            ),
          ),
        ),
      ],
    );
  }
}

class _TabButton extends StatelessWidget {
  const _TabButton({required this.item, required this.active, required this.onTap});

  final TabItem item;
  final bool active;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final duration = Motion.off(context) ? Duration.zero : Motion.medium;
    // The open tab is a light capsule in both themes (in dark mode the surface colour would sink into the bar).
    final dark = Theme.of(context).brightness == Brightness.dark;
    final capsule = dark ? c.ink : c.surface;
    final capsuleInk = dark ? c.bar : c.ink;
    final capsuleIcon = dark ? c.bar : c.accentInk;
    final icon = Stack(
      clipBehavior: Clip.none,
      children: [
        AppIcon(item.glyph, size: 23, color: active ? capsuleIcon : c.barIdle),
        if (item.badge > 0)
          Positioned(
            top: -7,
            right: -9,
            child: Container(
              constraints: const BoxConstraints(minWidth: 18),
              height: 18,
              padding: const EdgeInsets.symmetric(horizontal: 4),
              alignment: Alignment.center,
              decoration: BoxDecoration(
                color: c.badge,
                borderRadius: BorderRadius.circular(9),
                border: Border.all(color: c.bar, width: 2),
              ),
              child: Text(
                item.badge > 99 ? '99+' : '${item.badge}',
                style: TextStyle(fontSize: 10, height: 1, fontWeight: FontWeight.w800, color: c.badgeInk),
              ),
            ),
          ),
      ],
    );
    return Semantics(
      button: true,
      selected: active,
      label: item.badge > 0 ? '${item.label}, ${item.badge} new' : item.label,
      excludeSemantics: true,
      child: Tooltip(
        message: item.label,
        excludeFromSemantics: true,
        child: GestureDetector(
          behavior: HitTestBehavior.opaque,
          onTap: onTap,
          child: AnimatedContainer(
            duration: duration,
            curve: Motion.curve,
            height: 46,
            constraints: const BoxConstraints(minWidth: 46),
            padding: EdgeInsets.symmetric(horizontal: active ? 14 : 11.5),
            decoration: BoxDecoration(
              color: active ? capsule : capsule.withValues(alpha: 0),
              borderRadius: BorderRadius.circular(Radii.pill),
            ),
            child: Row(
              mainAxisSize: MainAxisSize.min,
              children: [
                icon,
                AnimatedSize(
                  duration: duration,
                  curve: Motion.curve,
                  child: active
                      ? Padding(
                          // Room for the count that sits on the icon's corner.
                          padding: EdgeInsets.only(left: item.badge > 0 ? 13 : 7),
                          child: Text(
                            item.label,
                            maxLines: 1,
                            style: context.text.labelMedium?.copyWith(color: capsuleInk, fontWeight: FontWeight.w700),
                          ),
                        )
                      : const SizedBox.shrink(),
                ),
              ],
            ),
          ),
        ),
      ),
    );
  }
}
