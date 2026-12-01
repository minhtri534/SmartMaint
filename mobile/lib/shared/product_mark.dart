import 'package:flutter/material.dart';

/// The logo "Tầng lệch" (docs/design/brand, chốt 16/11): four floors of a building section, the floor under service
/// slides out by a third in the accent colour. Drawn from the 32-unit master SVG; colours follow light / dark mode.
class ProductMark extends StatelessWidget {
  const ProductMark({super.key, this.size = 24, this.onDark = false});
  final double size;

  /// Drawn on a dark ground whatever the theme (the sign-in hero).
  final bool onDark;

  @override
  Widget build(BuildContext context) {
    final dark = onDark || Theme.of(context).brightness == Brightness.dark;
    return Semantics(
      label: 'SmartMaint',
      child: CustomPaint(
        size: Size.square(size),
        painter: _MarkPainter(
          ink: dark ? const Color(0xFFE6ECF4) : const Color(0xFF0F1B2D),
          accent: dark ? const Color(0xFF8DB4EA) : const Color(0xFF1F5FAE),
        ),
      ),
    );
  }
}

class _MarkPainter extends CustomPainter {
  _MarkPainter({required this.ink, required this.accent});
  final Color ink;
  final Color accent;

  @override
  void paint(Canvas canvas, Size size) {
    final k = size.width / 32;
    void slab(double x, double y, double w, Color color) => canvas.drawRRect(
          RRect.fromRectAndRadius(Rect.fromLTWH(x * k, y * k, w * k, 5 * k), Radius.circular(1.5 * k)),
          Paint()..color = color,
        );
    slab(4, 1.5, 11, ink);
    slab(4, 9.5, 18, ink);
    slab(10, 17.5, 18, accent);
    slab(4, 25.5, 18, ink);
  }

  @override
  bool shouldRepaint(_MarkPainter old) => old.ink != ink || old.accent != accent;
}
