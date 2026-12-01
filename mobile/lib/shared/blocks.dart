import 'package:flutter/material.dart';

import '../app/theme.dart';
import 'app_icons.dart';

/// A grouped, inset card (iOS "inset grouped" list): optional small header above, rows separated by hairlines.
class Section extends StatelessWidget {
  const Section({
    super.key,
    this.title,
    this.trailing,
    required this.children,
    this.footer,
    this.padded = false,
  });

  final String? title;
  final Widget? trailing;
  final List<Widget> children;
  final String? footer;

  /// true = one block of content with padding; false = rows that bring their own padding.
  final bool padded;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final rows = <Widget>[];
    for (var i = 0; i < children.length; i++) {
      if (i > 0 && !padded) rows.add(Divider(indent: Space.l, color: c.rule));
      rows.add(children[i]);
    }
    return Padding(
      padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.xl),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          if (title != null)
            Padding(
              padding: const EdgeInsets.fromLTRB(Space.xs, 0, Space.xs, Space.s),
              child: Row(
                children: [
                  Expanded(child: Text(title!, style: context.text.titleSmall)),
                  if (trailing != null) DefaultTextStyle(style: context.text.bodySmall!, child: trailing!),
                ],
              ),
            ),
          DecoratedBox(
            decoration: BoxDecoration(
              color: c.surface,
              borderRadius: BorderRadius.circular(Radii.card),
              border: Border.all(color: c.border),
            ),
            child: ClipRRect(
              borderRadius: BorderRadius.circular(Radii.card),
              child: padded
                  ? Padding(
                      padding: const EdgeInsets.all(Space.l),
                      child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: rows),
                    )
                  : Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: rows),
            ),
          ),
          if (footer != null)
            Padding(
              padding: const EdgeInsets.fromLTRB(Space.xs, Space.s, Space.xs, 0),
              child: Text(footer!, style: context.text.bodySmall),
            ),
        ],
      ),
    );
  }
}

/// One "label — value" row inside a [Section].
class InfoRow extends StatelessWidget {
  const InfoRow({super.key, required this.label, required this.value, this.sub, this.onTap, this.valueWidget});

  final String label;
  final String value;
  final String? sub;
  final VoidCallback? onTap;
  final Widget? valueWidget;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return InkWell(
      onTap: onTap,
      child: ConstrainedBox(
        constraints: const BoxConstraints(minHeight: Space.minTouch),
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: Space.l, vertical: Space.m),
          child: Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              SizedBox(width: 112, child: Text(label, style: context.text.bodyMedium?.copyWith(color: c.muted))),
              const SizedBox(width: Space.m),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    valueWidget ??
                        Text(
                          value,
                          style: context.text.bodyMedium?.copyWith(color: value == '—' ? c.faint : c.ink),
                        ),
                    if (sub != null) Text(sub!, style: context.text.bodySmall),
                  ],
                ),
              ),
              if (onTap != null) AppIcon(AppIcons.next, size: 20, color: c.faint),
            ],
          ),
        ),
      ),
    );
  }
}

/// The 5 web Badge tones as a soft pill with a dot at the start (web rule U4).
class Pill extends StatelessWidget {
  const Pill(this.label, {super.key, this.tone = Tone.neutral, this.dot = true});

  final String label;
  final Tone tone;
  final bool dot;

  @override
  Widget build(BuildContext context) {
    final p = context.colors.pills[tone]!;
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 9, vertical: 3),
      decoration: BoxDecoration(color: p.bg, borderRadius: BorderRadius.circular(Radii.pill)),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          if (dot) ...[
            Container(width: 6, height: 6, decoration: BoxDecoration(color: p.ink, shape: BoxShape.circle)),
            const SizedBox(width: 6),
          ],
          Text(label, style: context.text.labelSmall?.copyWith(color: p.ink, fontWeight: FontWeight.w600)),
        ],
      ),
    );
  }
}

enum BannerTone { info, notice, danger }

/// A sentence above the content (the web's Alert): info = blue, notice = amber, danger = orange.
class InfoBanner extends StatelessWidget {
  const InfoBanner(this.text, {super.key, this.tone = BannerTone.info, this.action});

  final String text;
  final BannerTone tone;
  final Widget? action;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final p = switch (tone) {
      BannerTone.info => c.pills[Tone.accent]!,
      BannerTone.notice => c.pills[Tone.warning]!,
      BannerTone.danger => c.pills[Tone.negative]!,
    };
    final icon = switch (tone) {
      BannerTone.info => AppIcons.info,
      BannerTone.notice => AppIcons.clock,
      BannerTone.danger => AppIcons.error,
    };
    return Padding(
      padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.m),
      child: Container(
        padding: const EdgeInsets.all(Space.m),
        decoration: BoxDecoration(color: p.bg, borderRadius: BorderRadius.circular(Radii.control)),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                AppIcon(icon, size: 18, color: p.ink),
                const SizedBox(width: Space.s),
                Expanded(child: Text(text, style: context.text.bodyMedium?.copyWith(color: p.ink))),
              ],
            ),
            if (action != null) Padding(padding: const EdgeInsets.only(top: Space.m), child: action),
          ],
        ),
      ),
    );
  }
}

/// Loading: grey bars at the real size of the content, no shimmer (web rule U9).
class LoadingBlock extends StatelessWidget {
  const LoadingBlock({super.key, this.rows = 3});

  final int rows;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    Widget bar(double w, double h) => Container(
          width: w,
          height: h,
          decoration: BoxDecoration(color: c.raised, borderRadius: BorderRadius.circular(6)),
        );
    return Semantics(
      label: 'Loading',
      child: Section(
        children: [
          for (var i = 0; i < rows; i++)
            Padding(
              padding: const EdgeInsets.all(Space.l),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [bar(200, 16), const SizedBox(height: 8), bar(140, 12)],
              ),
            ),
        ],
      ),
    );
  }
}

/// Error: one sentence and Retry, inside the block (web rule U9).
class ErrorBlock extends StatelessWidget {
  const ErrorBlock({super.key, required this.message, required this.onRetry});

  final String message;
  final VoidCallback onRetry;

  @override
  Widget build(BuildContext context) {
    return Section(
      padded: true,
      children: [
        Text(message, style: context.text.bodyMedium),
        const SizedBox(height: Space.s),
        Align(alignment: Alignment.centerLeft, child: TextButton(onPressed: onRetry, child: const Text('Retry'))),
      ],
    );
  }
}

/// Empty: a dashed frame and one sentence (web rule U9), optionally the next step.
class EmptyBlock extends StatelessWidget {
  const EmptyBlock(this.text, {super.key, this.action});

  final String text;
  final Widget? action;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return Padding(
      padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.xl),
      child: CustomPaint(
        painter: _DashedBorder(c.border),
        child: Padding(
          padding: const EdgeInsets.symmetric(horizontal: Space.l, vertical: Space.xl),
          child: Column(
            children: [
              Text(text, textAlign: TextAlign.center, style: context.text.bodyMedium?.copyWith(color: c.muted)),
              if (action != null) Padding(padding: const EdgeInsets.only(top: Space.m), child: action),
            ],
          ),
        ),
      ),
    );
  }
}

class _DashedBorder extends CustomPainter {
  _DashedBorder(this.color);
  final Color color;

  @override
  void paint(Canvas canvas, Size size) {
    final paint = Paint()
      ..color = color
      ..style = PaintingStyle.stroke
      ..strokeWidth = 1.2;
    final path = Path()
      ..addRRect(RRect.fromRectAndRadius(Offset.zero & size, const Radius.circular(Radii.card)));
    for (final metric in path.computeMetrics()) {
      for (var d = 0.0; d < metric.length; d += 9) {
        canvas.drawPath(metric.extractPath(d, d + 5), paint);
      }
    }
  }

  @override
  bool shouldRepaint(_DashedBorder old) => old.color != color;
}

/// The data-driven line under a page title (web rule U5), e.g. "2 open, 1 with a technician".
class PageSummary extends StatelessWidget {
  const PageSummary(this.text, {super.key});
  final String text;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.fromLTRB(Space.gutter + Space.xs, 0, Space.gutter, Space.l),
        child: Text(text, style: context.text.bodyMedium?.copyWith(color: context.colors.muted)),
      );
}

/// A white card on the page (A+): rounded, hairline border, the whole card tappable when [onTap] is set.
class AppCard extends StatelessWidget {
  const AppCard({super.key, required this.child, this.onTap, this.padding = const EdgeInsets.all(Space.l), this.color});

  final Widget child;
  final VoidCallback? onTap;
  final EdgeInsetsGeometry padding;
  final Color? color;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final shape = RoundedRectangleBorder(
      borderRadius: BorderRadius.circular(Radii.card + 2),
      side: BorderSide(color: c.border),
    );
    return Material(
      color: color ?? c.surface,
      shape: shape,
      clipBehavior: Clip.antiAlias,
      child: InkWell(onTap: onTap, child: Padding(padding: padding, child: child)),
    );
  }
}

/// A person as a round badge with their initials (no photos in the API).
class Initials extends StatelessWidget {
  const Initials(this.text, {super.key, this.size = 38, this.tone = Tone.accent});

  final String text;
  final double size;
  final Tone tone;

  @override
  Widget build(BuildContext context) {
    final p = context.colors.pills[tone]!;
    return Container(
      width: size,
      height: size,
      alignment: Alignment.center,
      decoration: BoxDecoration(color: p.bg, shape: BoxShape.circle),
      child: Text(
        text,
        style: TextStyle(fontSize: size * 0.36, fontWeight: FontWeight.w700, color: p.ink),
      ),
    );
  }
}

/// A small grey heading above a block, inside the page gutter (A+ "Waiting · 2").
class BlockLabel extends StatelessWidget {
  const BlockLabel(this.text, {super.key, this.trailing});
  final String text;
  final String? trailing;

  @override
  Widget build(BuildContext context) => Padding(
        padding: const EdgeInsets.fromLTRB(Space.xs, 0, Space.xs, Space.s),
        child: Row(
          children: [
            Expanded(child: Text(text, style: context.text.labelMedium)),
            if (trailing != null) Text(trailing!, style: context.text.labelSmall),
          ],
        ),
      );
}
