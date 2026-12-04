import 'package:flutter/material.dart';

import '../app/theme.dart';
import 'motion.dart';

/*
 * Direction 3 "header band" (Leader 01/12, mockup https://claude.ai/artifact/9mRvhfFYZdaEviBjTdHjnm): the top of
 * every screen is navy — the colour of the tab bar — with the faint 24 px grid of a building drawing and a slow cyan
 * glow; the band ends with rounded corners and the white cards start right under it. Rule M12 in mobile/README.md.
 */

const _grid = 24.0;

/// The navy ground with its grid and glow, without shape or content: behind app bars and inside [HeroBand].
class HeroBackdrop extends StatelessWidget {
  const HeroBackdrop({super.key, this.gridShift = 0, this.glow = true});

  /// Moves the grid up by this many pixels, so a band that starts lower on the screen lines up with the grid of
  /// the bar above it.
  final double gridShift;
  final bool glow;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return ColoredBox(
      color: c.hero,
      child: Stack(
        clipBehavior: Clip.hardEdge,
        fit: StackFit.expand,
        children: [
          CustomPaint(painter: BlueprintGrid(c.heroLine, shift: gridShift)),
          if (glow) const Positioned(right: -130, top: -150, child: GlowSpot(size: 300)),
        ],
      ),
    );
  }
}

/// A navy block with rounded bottom corners that holds the top of a screen (title, greeting, main action).
/// Text and icons inside default to the light hero colours.
class HeroBand extends StatelessWidget {
  const HeroBand({
    super.key,
    required this.child,
    this.padding = const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.xl),
    this.gridShift = 0,
    this.glow = true,
  });

  final Widget child;
  final EdgeInsetsGeometry padding;
  final double gridShift;
  final bool glow;

  static const radius = Radius.circular(Radii.hero);

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return ClipRRect(
      borderRadius: const BorderRadius.vertical(bottom: radius),
      child: Stack(
        children: [
          Positioned.fill(child: HeroBackdrop(gridShift: gridShift, glow: glow)),
          Padding(
            padding: padding,
            child: IconTheme.merge(
              data: IconThemeData(color: c.heroInk),
              child: DefaultTextStyle.merge(style: TextStyle(color: c.heroInk), child: child),
            ),
          ),
        ],
      ),
    );
  }
}

/// Faint grid lines, like a building drawing (the web's "Bản vẽ" palette).
class BlueprintGrid extends CustomPainter {
  BlueprintGrid(this.color, {this.shift = 0});
  final Color color;
  final double shift;

  @override
  void paint(Canvas canvas, Size size) {
    final paint = Paint()
      ..color = color
      ..strokeWidth = 1;
    for (var x = 0.0; x < size.width; x += _grid) {
      canvas.drawLine(Offset(x, 0), Offset(x, size.height), paint);
    }
    for (var y = -(shift % _grid); y < size.height; y += _grid) {
      if (y >= 0) canvas.drawLine(Offset(0, y), Offset(size.width, y), paint);
    }
  }

  @override
  bool shouldRepaint(BlueprintGrid old) => old.color != color || old.shift != shift;
}

/// A round 46 dp icon button for the band (QR scanner, back): see-through white on navy.
class BandIconButton extends StatelessWidget {
  const BandIconButton({super.key, required this.icon, required this.tooltip, required this.onPressed, this.size = 46});

  final Widget icon;
  final String tooltip;
  final VoidCallback onPressed;
  final double size;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return Tooltip(
      message: tooltip,
      child: Material(
        color: c.heroInk.withValues(alpha: 0.1),
        shape: CircleBorder(side: BorderSide(color: c.heroInk.withValues(alpha: 0.18))),
        child: InkWell(
          customBorder: const CircleBorder(),
          onTap: onPressed,
          child: SizedBox.square(
            dimension: size,
            child: Center(child: IconTheme.merge(data: IconThemeData(color: c.heroInk, size: 22), child: icon)),
          ),
        ),
      ),
    );
  }
}
