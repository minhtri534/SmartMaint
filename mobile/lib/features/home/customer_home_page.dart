import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../app/theme.dart';
import '../../core/format.dart';
import '../../shared/app_icons.dart';
import '../../shared/blocks.dart';
import '../../shared/buttons.dart';
import '../../shared/motion.dart';
import '../../shared/page.dart';
import '../auth/auth_controller.dart';
import '../cases/case_models.dart';
import '../cases/cases_api.dart';
import '../cases/widgets/case_widgets.dart';
import 'home_figures.dart';

/// EMP-01 Customer home (A+ 01/12): "Where is my request?" — the request furthest along as a big tracked card,
/// the main action at the top (the floating tab bar leaves no room for a pinned button), the other open requests,
/// two figures, then what was closed and what breaks most.
class CustomerHomePage extends ConsumerWidget {
  const CustomerHomePage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final cases = ref.watch(casesProvider);
    final user = ref.watch(currentUserProvider);
    final data = cases.value ?? const <CaseSummary>[];
    final now = DateTime.now();
    final open = data.where((c) => !c.status.isFinal).toList()..sort((a, b) => b.submittedAt.compareTo(a.submittedAt));
    final current = pickNowCase(data);
    final others = open.where((c) => c.id != current?.id).toList();
    final checking = data.where((c) => c.status == CaseStatus.completed).length;
    final notFixed = open.where((c) => c.status != CaseStatus.completed).length;
    final fixed30 = data.where((c) {
      final done = Fmt.parse(c.completedAt);
      return (c.status == CaseStatus.completed || c.status == CaseStatus.closed) &&
          done != null &&
          now.difference(done).inDays < 30;
    }).length;
    final avgDays = averageFixDays(data);
    final closed = data.where((c) => c.status == CaseStatus.closed).toList()
      ..sort((a, b) => (b.completedAt ?? '').compareTo(a.completedAt ?? ''));
    final place = (current ?? (data.isEmpty ? null : data.first))?.location;

    final summary = [
      if (notFixed > 0) '$notFixed ${notFixed == 1 ? 'request' : 'requests'} open',
      if (checking > 0) '$checking fixed and waiting for the building to check',
    ];
    final firstName = user.fullName.trim().split(RegExp(r'\s+')).last;

    return HeaderPage(
      onRefresh: () => ref.refresh(casesProvider.future),
      children: [
        _gutter(
          Row(
            children: [
              Initials(initialsOf(user.fullName), size: 42),
              const SizedBox(width: Space.m),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text('Hi, $firstName', style: context.text.titleLarge),
                    Text(
                      place == null ? 'Customer' : '${place.buildingName} · ${place.roomName}',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: context.text.bodySmall,
                    ),
                  ],
                ),
              ),
            ],
          ),
        ),
        if (cases.value != null)
          Padding(
            padding: const EdgeInsets.fromLTRB(Space.gutter + Space.xs, Space.m, Space.gutter, 0),
            child: Text(
              summary.isEmpty ? 'Nothing open. Report a problem when something breaks.' : '${summary.join(', ')}.',
              style: context.text.bodyMedium?.copyWith(color: context.colors.muted),
            ),
          ),
        _gutter(
          Row(
            children: [
              Expanded(
                child: PrimaryButton(
                  label: 'Report a problem',
                  icon: AppIcons.add,
                  onPressed: () => context.push('/requests/new'),
                ),
              ),
              const SizedBox(width: Space.m - 2),
              _SquareButton(
                glyph: AppIcons.scan,
                label: 'Scan a QR label',
                onTap: () => context.push('/scan'),
              ),
            ],
          ),
          top: Space.l,
        ),
        if (cases.isLoading && cases.value == null)
          const Padding(padding: EdgeInsets.only(top: Space.xl), child: LoadingBlock())
        else if (cases.hasError && cases.value == null)
          Padding(
            padding: const EdgeInsets.only(top: Space.xl),
            child: ErrorBlock(message: '${cases.error}', onRetry: () => ref.invalidate(casesProvider)),
          )
        else ...[
          if (current == null)
            const Padding(
              padding: EdgeInsets.only(top: Space.xl),
              child: EmptyBlock('Nothing open. Your requests show here while they are being handled.'),
            )
          else
            _gutter(Enter(child: _NowCard(current)), top: Space.xl),
          if (others.isNotEmpty)
            _gutter(
              Enter(
                index: 1,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    BlockLabel('Also open · ${others.length}'),
                    _list(context, [for (final c in others.take(5)) CaseTile(c: c, note: requestNote(c))]),
                  ],
                ),
              ),
              top: Space.xl,
            ),
          if (data.isNotEmpty)
            _gutter(
              Enter(
                index: 2,
                child: IntrinsicHeight(
                  child: Row(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      Expanded(child: _Figure(value: fixed30, label: 'fixed in the last 30 days')),
                      const SizedBox(width: Space.m - 2),
                      Expanded(
                        child: avgDays == null
                            ? const _Figure(text: '—', label: 'average time to fix')
                            : _Figure(value: double.parse(avgDays.toStringAsFixed(1)), suffix: ' days', label: 'average time to fix'),
                      ),
                    ],
                  ),
                ),
              ),
              top: Space.xl,
            ),
          if (closed.isNotEmpty)
            _gutter(
              Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  const BlockLabel('Recently closed'),
                  _list(context, [for (final c in closed.take(5)) CaseTile(c: c, note: requestNote(c))]),
                ],
              ),
              top: Space.xl,
            ),
          if (data.isNotEmpty) Padding(padding: const EdgeInsets.only(top: Space.xl), child: _Breakdown(cases: data)),
        ],
      ],
    );
  }

  static Widget _gutter(Widget child, {double top = 0}) =>
      Padding(padding: EdgeInsets.fromLTRB(Space.gutter, top, Space.gutter, 0), child: child);

  static Widget _list(BuildContext context, List<Widget> rows) {
    final c = context.colors;
    return AppCard(
      padding: EdgeInsets.zero,
      child: Column(
        children: [
          for (var i = 0; i < rows.length; i++) ...[
            if (i > 0) Divider(height: 1, indent: Space.l + 50, color: c.rule),
            rows[i],
          ],
        ],
      ),
    );
  }
}

/// The request furthest along: fault, code, status, the five-step track, then who works on it and the deadline.
class _NowCard extends StatelessWidget {
  const _NowCard(this.c);
  final CaseSummary c;

  @override
  Widget build(BuildContext context) {
    final colors = context.colors;
    final tech = c.technician;
    final (String line, String? sub) = switch (c.status) {
      CaseStatus.inProgress || CaseStatus.reopened when tech != null => (
          '${tech.fullName} started ${c.slaStartedAt != null ? Fmt.relative(c.slaStartedAt) : 'the work'}',
          c.dueAt != null ? 'Due ${Fmt.dateTime(c.dueAt)}' : null,
        ),
      CaseStatus.accepted when tech != null => (
          '${tech.fullName} accepted the job',
          c.plannedStartAt != null ? 'Planned ${Fmt.dateTime(c.plannedStartAt)}' : null,
        ),
      _ => (requestNote(c), null),
    };
    return AppCard(
      onTap: () => context.push('/cases/${c.id}'),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              FaultIcon(c.serviceTypeName, size: 42, planned: c.isPreventive),
              const SizedBox(width: Space.m),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      c.title.isEmpty ? c.serviceTypeName : c.title,
                      maxLines: 2,
                      overflow: TextOverflow.ellipsis,
                      style: context.text.titleMedium,
                    ),
                    CodeText(c.code, style: context.text.bodySmall),
                  ],
                ),
              ),
              const SizedBox(width: Space.s),
              StatusPill(c.status),
            ],
          ),
          const SizedBox(height: Space.l + 2),
          RequestTrack(c),
          const SizedBox(height: Space.l),
          Divider(height: 1, color: colors.rule),
          const SizedBox(height: Space.m),
          Row(
            children: [
              if (tech != null) ...[
                Initials(initialsOf(tech.fullName), size: 32, tone: Tone.positive),
                const SizedBox(width: Space.m - 2),
              ],
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(line, style: context.text.bodyMedium?.copyWith(fontWeight: FontWeight.w600)),
                    if (sub != null) Text(sub, style: context.text.bodySmall),
                  ],
                ),
              ),
            ],
          ),
        ],
      ),
    );
  }
}

/// A 52 dp square secondary button with only an icon (next to the main button).
class _SquareButton extends StatelessWidget {
  const _SquareButton({required this.glyph, required this.label, required this.onTap});
  final Glyph glyph;
  final String label;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return Tooltip(
      message: label,
      child: Material(
        color: c.surface,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(Radii.control), side: BorderSide(color: c.border)),
        child: InkWell(
          borderRadius: BorderRadius.circular(Radii.control),
          onTap: onTap,
          child: SizedBox.square(dimension: 52, child: Center(child: AppIcon(glyph, size: 24, semanticLabel: label))),
        ),
      ),
    );
  }
}

/// One figure: a number that counts up, a grey line under it.
class _Figure extends StatelessWidget {
  const _Figure({this.value, this.text, this.suffix = '', required this.label});
  final num? value;
  final String? text;
  final String suffix;
  final String label;

  @override
  Widget build(BuildContext context) {
    final style = context.text.titleLarge?.copyWith(fontSize: 24);
    return AppCard(
      padding: const EdgeInsets.symmetric(horizontal: Space.l - 2, vertical: Space.m),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          value == null ? Text(text ?? '—', style: style) : CountUp(value!, style: style, suffix: suffix),
          Text(label, style: context.text.bodySmall),
        ],
      ),
    );
  }
}

/// "What you reported": the share of each fault group, as bars (the web draws a donut).
class _Breakdown extends StatelessWidget {
  const _Breakdown({required this.cases});
  final List<CaseSummary> cases;

  @override
  Widget build(BuildContext context) {
    final colors = context.colors;
    final counts = <String, int>{};
    for (final c in cases) {
      final group = c.serviceTypeName.split(' · ').first;
      counts[group] = (counts[group] ?? 0) + 1;
    }
    final rows = counts.entries.toList()..sort((a, b) => b.value.compareTo(a.value));
    final top = rows.take(4).toList();
    final rest = rows.skip(4).fold(0, (n, e) => n + e.value);
    if (rest > 0) top.add(MapEntry('Other', rest));
    final max = top.first.value;
    return Section(
      title: 'What you reported',
      padded: true,
      children: [
        for (final e in top)
          Padding(
            padding: const EdgeInsets.symmetric(vertical: Space.xs + 2),
            child: Row(
              children: [
                FaultIcon(e.key, size: 26),
                const SizedBox(width: Space.s),
                SizedBox(width: 104, child: Text(e.key, maxLines: 1, overflow: TextOverflow.ellipsis, style: context.text.bodyMedium)),
                Expanded(
                  child: ClipRRect(
                    borderRadius: BorderRadius.circular(4),
                    child: LinearProgressIndicator(
                      value: e.value / max,
                      minHeight: 8,
                      backgroundColor: colors.raised,
                      color: colors.categories[faultGroupOf(e.key)]!.ink,
                    ),
                  ),
                ),
                SizedBox(
                  width: 36,
                  child: Text(
                    '${e.value}',
                    textAlign: TextAlign.right,
                    style: context.text.bodyMedium?.copyWith(fontFeatures: const [FontFeature.tabularFigures()]),
                  ),
                ),
              ],
            ),
          ),
      ],
    );
  }
}
