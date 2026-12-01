import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../app/theme.dart';
import 'app_icons.dart';

/// Share of the track the knob must travel before the action fires.
const slideThreshold = 0.8;

/// true once a drag of [dx] on a track with [travel] room has gone far enough to fire (A+ "slide to start").
bool slideReached(double dx, double travel) => travel > 0 && dx / travel >= slideThreshold;

/// "Slide to start work" (A+ 01/12, idea from direction B): a pocket-safe button for the technician's next job. The
/// knob springs back unless it passes [slideThreshold]. TalkBack users get a plain double-tap action instead.
class SlideAction extends StatefulWidget {
  const SlideAction({super.key, required this.label, required this.onDone, this.loading = false});

  final String label;
  final Future<void> Function() onDone;
  final bool loading;

  @override
  State<SlideAction> createState() => _SlideActionState();
}

class _SlideActionState extends State<SlideAction> with SingleTickerProviderStateMixin {
  static const _height = 52.0;
  static const _knob = 44.0;
  double _dx = 0;
  bool _busy = false;
  late final AnimationController _back = AnimationController(vsync: this, duration: Motion.medium)
    ..addListener(() => setState(() => _dx = _from * (1 - Curves.easeOut.transform(_back.value))));
  double _from = 0;

  @override
  void dispose() {
    _back.dispose();
    super.dispose();
  }

  Future<void> _fire() async {
    if (_busy) return;
    HapticFeedback.mediumImpact();
    setState(() => _busy = true);
    try {
      await widget.onDone();
    } finally {
      if (mounted) {
        setState(() => _busy = false);
        _springBack();
      }
    }
  }

  void _springBack() {
    _from = _dx;
    if (Motion.off(context)) {
      setState(() => _dx = 0);
    } else {
      _back.forward(from: 0);
    }
  }

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final busy = _busy || widget.loading;
    return LayoutBuilder(
      builder: (context, box) {
        final travel = box.maxWidth - _knob - 8;
        final progress = travel <= 0 ? 0.0 : (_dx / travel).clamp(0.0, 1.0);
        return Semantics(
          button: true,
          label: widget.label,
          onTap: busy ? null : _fire,
          excludeSemantics: true,
          child: Container(
            height: _height,
            decoration: BoxDecoration(
              color: c.raised,
              borderRadius: BorderRadius.circular(Radii.pill),
              border: Border.all(color: c.border),
            ),
            child: Stack(
              alignment: Alignment.center,
              children: [
                Opacity(
                  opacity: 1 - progress,
                  child: Text(widget.label, style: context.text.labelLarge?.copyWith(color: c.muted, fontSize: 15)),
                ),
                Positioned(
                  left: 4 + _dx,
                  top: 3,
                  child: GestureDetector(
                    onHorizontalDragStart: busy ? null : (_) => _back.stop(),
                    onHorizontalDragUpdate: busy ? null : (d) => setState(() => _dx = (_dx + d.delta.dx).clamp(0, travel)),
                    onHorizontalDragEnd: busy
                        ? null
                        : (_) {
                            if (slideReached(_dx, travel)) {
                              setState(() => _dx = travel);
                              _fire();
                            } else {
                              _springBack();
                            }
                          },
                    child: Container(
                      width: _knob,
                      height: _knob,
                      decoration: BoxDecoration(
                        shape: BoxShape.circle,
                        gradient: c.brand,
                        boxShadow: [BoxShadow(color: c.brandFrom.withValues(alpha: 0.45), blurRadius: 12, offset: const Offset(0, 5), spreadRadius: -4)],
                      ),
                      alignment: Alignment.center,
                      child: busy
                          ? SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2.2, color: c.onBrand))
                          : AppIcon(AppIcons.forward, size: 22, color: c.onBrand),
                    ),
                  ),
                ),
              ],
            ),
          ),
        );
      },
    );
  }
}
