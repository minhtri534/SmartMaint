import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../app/theme.dart';
import 'app_icons.dart';

/// The one main action of a screen (web rule U2): the blue → cyan gradient, full width, 52 dp tall.
class PrimaryButton extends StatelessWidget {
  const PrimaryButton({super.key, required this.label, required this.onPressed, this.loading = false, this.icon});

  final String label;
  final VoidCallback? onPressed;
  final bool loading;
  final Glyph? icon;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final enabled = onPressed != null && !loading;
    return Semantics(
      button: true,
      enabled: enabled,
      label: label,
      child: Opacity(
        opacity: onPressed == null ? 0.5 : 1,
        child: DecoratedBox(
          decoration: BoxDecoration(gradient: c.brand, borderRadius: BorderRadius.circular(Radii.control)),
          child: Material(
            type: MaterialType.transparency,
            child: InkWell(
              borderRadius: BorderRadius.circular(Radii.control),
              onTap: enabled
                  ? () {
                      HapticFeedback.lightImpact();
                      onPressed!();
                    }
                  : null,
              child: SizedBox(
                height: 52,
                width: double.infinity,
                child: Center(
                  child: loading
                      ? SizedBox.square(
                          dimension: 22,
                          child: CircularProgressIndicator(strokeWidth: 2.4, color: c.onBrand),
                        )
                      : Row(
                          mainAxisSize: MainAxisSize.min,
                          children: [
                            if (icon != null) ...[AppIcon(icon!, color: c.onBrand, size: 20), const SizedBox(width: 8)],
                            Flexible(
                              child: Text(
                                label,
                                overflow: TextOverflow.ellipsis,
                                style: context.text.labelLarge?.copyWith(color: c.onBrand),
                              ),
                            ),
                          ],
                        ),
                ),
              ),
            ),
          ),
        ),
      ),
    );
  }
}

/// Secondary actions: an outlined button. [danger] = cancel / decline (orange text, web's "danger").
class SecondaryButton extends StatelessWidget {
  const SecondaryButton({
    super.key,
    required this.label,
    required this.onPressed,
    this.icon,
    this.danger = false,
    this.loading = false,
    this.expand = true,
  });

  final String label;
  final VoidCallback? onPressed;
  final Glyph? icon;
  final bool danger;
  final bool loading;
  final bool expand;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final color = danger ? c.negative : c.ink;
    final child = loading
        ? SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2.2, color: color))
        : Text(label, overflow: TextOverflow.ellipsis);
    final style = OutlinedButton.styleFrom(
      foregroundColor: color,
      side: BorderSide(color: danger ? c.negative.withValues(alpha: 0.5) : c.border),
      backgroundColor: c.surface,
      minimumSize: Size(expand ? double.infinity : Space.minTouch, 50),
    );
    return icon == null || loading
        ? OutlinedButton(onPressed: loading ? null : onPressed, style: style, child: child)
        : OutlinedButton.icon(onPressed: onPressed, style: style, icon: AppIcon(icon!, size: 20, color: color), label: child);
  }
}
