import 'package:flutter/material.dart';
import 'package:flutter_animate/flutter_animate.dart';

import '../app/theme.dart';

/*
 * Motion (A+ 01/12, rule M9; package flutter_animate, BSD-3, approved 01/12). Light: things fade up into place once,
 * numbers count up, the step in progress breathes. Every widget here shows the end state at once when the phone's
 * "remove animations" setting is on.
 */

/// Fades and lifts [child] into place once, [index] steps after the first item of the screen (stagger).
class Enter extends StatelessWidget {
  const Enter({super.key, required this.child, this.index = 0});

  final Widget child;
  final int index;

  @override
  Widget build(BuildContext context) {
    if (Motion.off(context)) return child;
    return child
        .animate(delay: Motion.step * index.clamp(0, 8))
        .fadeIn(duration: Motion.slow, curve: Motion.curve)
        .moveY(begin: 10, end: 0, duration: Motion.slow, curve: Motion.curve);
  }
}

/// A whole number that counts up from 0 the first time it shows, then eases to each new value.
class CountUp extends StatelessWidget {
  const CountUp(this.value, {super.key, this.style, this.suffix = ''});

  final num value;
  final TextStyle? style;
  final String suffix;

  String _format(double v) => value is int ? v.round().toString() : v.toStringAsFixed(1);

  @override
  Widget build(BuildContext context) {
    final s = (style ?? const TextStyle()).copyWith(fontFeatures: const [FontFeature.tabularFigures()]);
    if (Motion.off(context)) return Text('${_format(value.toDouble())}$suffix', style: s);
    return TweenAnimationBuilder<double>(
      tween: Tween(begin: 0, end: value.toDouble()),
      duration: const Duration(milliseconds: 700),
      curve: Motion.curve,
      builder: (_, v, _) => Text('${_format(v)}$suffix', style: s),
    );
  }
}

/// The dot of the step in progress: a ring that grows and fades, over and over (A+ track and timeline).
class PulseDot extends StatefulWidget {
  const PulseDot({super.key, this.size = 14, required this.color, this.fill});

  final double size;
  final Color color;

  /// The inside of the dot; null = a hollow ring in [color].
  final Color? fill;

  @override
  State<PulseDot> createState() => _PulseDotState();
}

class _PulseDotState extends State<PulseDot> with SingleTickerProviderStateMixin {
  late final _ctrl = AnimationController(vsync: this, duration: const Duration(milliseconds: 1800));

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (Motion.off(context)) {
      _ctrl.stop();
    } else if (!_ctrl.isAnimating) {
      _ctrl.repeat();
    }
  }

  @override
  void dispose() {
    _ctrl.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final dot = Container(
      width: widget.size,
      height: widget.size,
      decoration: BoxDecoration(
        shape: BoxShape.circle,
        color: widget.fill ?? context.colors.surface,
        border: Border.all(color: widget.color, width: 3),
      ),
    );
    return AnimatedBuilder(
      animation: _ctrl,
      child: dot,
      builder: (_, child) {
        final t = Curves.easeOut.transform(_ctrl.value);
        return DecoratedBox(
          decoration: BoxDecoration(
            shape: BoxShape.circle,
            boxShadow: [
              BoxShadow(color: widget.color.withValues(alpha: 0.4 * (1 - t)), spreadRadius: 9 * t),
            ],
          ),
          child: child,
        );
      },
    );
  }
}

/// A soft cyan → blue light that slowly breathes, behind the dark block of the sign-in screen.
class GlowSpot extends StatelessWidget {
  const GlowSpot({super.key, this.size = 320});
  final double size;

  @override
  Widget build(BuildContext context) {
    final glow = Container(
      width: size,
      height: size,
      decoration: const BoxDecoration(
        shape: BoxShape.circle,
        gradient: RadialGradient(
          colors: [Color(0x732CC6EA), Color(0x2E2F6FED), Color(0x002F6FED)],
          stops: [0, 0.45, 1],
        ),
      ),
    );
    if (Motion.off(context)) return glow;
    return glow
        .animate(onPlay: (c) => c.repeat(reverse: true))
        .scaleXY(begin: 1, end: 1.08, duration: 3.seconds, curve: Curves.easeInOut)
        .fade(begin: 0.75, end: 1, duration: 3.seconds);
  }
}
