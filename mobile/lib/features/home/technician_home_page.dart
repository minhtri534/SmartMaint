import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:intl/intl.dart';

import '../../app/theme.dart';
import '../../core/api_error.dart';
import '../../core/format.dart';
import '../../shared/app_icons.dart';
import '../../shared/blocks.dart';
import '../../shared/motion.dart';
import '../../shared/page.dart';
import '../../shared/slide_action.dart';
import '../auth/auth_controller.dart';
import '../cases/case_models.dart';
import '../cases/cases_api.dart';
import '../cases/sla.dart';
import '../cases/widgets/case_widgets.dart';
import 'home_figures.dart';

/// TEC-01 Technician home (A+ 01/12): "What do I do now?" — the week at a glance, the next job with a pocket-safe
/// "slide to start", then the open jobs by deadline. The Jobs tab holds the full lists, so nothing here links to it.
class TechnicianHomePage extends ConsumerWidget {
  const TechnicianHomePage({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final cases = ref.watch(casesProvider);
    final me = ref.watch(currentUserProvider).id;
    final data = (cases.value ?? const <CaseSummary>[]).where((c) => c.technician?.id == me).toList();
    // Meeting 07/11: a job given to the technician waits as "approved" until they accept it.
    final newJobs = data.where((c) => c.status == CaseStatus.approved || c.status == CaseStatus.reopened).toList();
    final working = data.where((c) => c.status == CaseStatus.accepted || c.status == CaseStatus.inProgress).toList();
    final onHold = data.where((c) => c.status == CaseStatus.onHold).toList();
    final next = pickNextJob(data);
    final byDeadline = [...newJobs, ...working, ...onHold].where((c) => c.id != next?.id).toList()
      ..sort((a, b) => (a.dueAt ?? '9999').compareTo(b.dueAt ?? '9999'));
    final overdue = [...newJobs, ...working, ...onHold].where(isOverdue).length;

    final summary = [
      if (newJobs.isNotEmpty) '${newJobs.length} new ${newJobs.length == 1 ? 'job waits' : 'jobs wait'} for your answer',
      if (working.isNotEmpty) '${working.length} in hand',
      if (overdue > 0) '$overdue past the deadline',
    ];

    return HeaderPage(
      onRefresh: () => ref.refresh(casesProvider.future),
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(Space.gutter + Space.xs, 0, Space.gutter, 0),
          child: Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(DateFormat('EEEE, d MMMM', 'en_GB').format(DateTime.now()), style: context.text.labelMedium),
                    Text('Today', style: context.text.displaySmall),
                  ],
                ),
              ),
              _RoundButton(glyph: AppIcons.scan, label: 'Scan a QR label', onTap: () => context.push('/scan')),
            ],
          ),
        ),
        if (cases.value != null)
          Padding(
            padding: const EdgeInsets.fromLTRB(Space.gutter + Space.xs, Space.xs, Space.gutter, 0),
            child: Text(
              summary.isEmpty ? 'Nothing assigned to you right now.' : '${summary.join(', ')}.',
              style: context.text.bodyMedium?.copyWith(color: context.colors.muted),
            ),
          ),
        if (cases.isLoading && cases.value == null)
          const Padding(padding: EdgeInsets.only(top: Space.xl), child: LoadingBlock())
        else if (cases.hasError && cases.value == null)
          Padding(
            padding: const EdgeInsets.only(top: Space.xl),
            child: ErrorBlock(message: '${cases.error}', onRetry: () => ref.invalidate(casesProvider)),
          )
        else ...[
          _gutter(Enter(child: _WeekStrip(cases: data)), top: Space.l),
          if (next != null)
            _gutter(
              Enter(
                index: 1,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    BlockLabel(next.plannedStartAt != null ? 'Next · planned ${_when(next.plannedStartAt)}' : 'Next'),
                    _NextJob(next),
                  ],
                ),
              ),
              top: Space.xl,
            ),
          if (byDeadline.isEmpty && next == null)
            const Padding(
              padding: EdgeInsets.only(top: Space.xl),
              child: EmptyBlock('Nothing to do right now. New jobs from the staff appear here.'),
            )
          else if (byDeadline.isNotEmpty)
            _gutter(
              Enter(
                index: 2,
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.stretch,
                  children: [
                    const BlockLabel('By deadline', trailing: 'soonest first'),
                    AppCard(
                      padding: EdgeInsets.zero,
                      child: Column(
                        children: [
                          for (var i = 0; i < byDeadline.length && i < 8; i++) ...[
                            if (i > 0) Divider(height: 1, indent: Space.l + 50, color: context.colors.rule),
                            CaseTile(c: byDeadline[i], note: jobNote(byDeadline[i])),
                          ],
                        ],
                      ),
                    ),
                  ],
                ),
              ),
              top: Space.xl,
            ),
        ],
      ],
    );
  }

  static Widget _gutter(Widget child, {double top = 0}) =>
      Padding(padding: EdgeInsets.fromLTRB(Space.gutter, top, Space.gutter, 0), child: child);

  /// "14:30" today, else "Wed 3 Dec, 14:30".
  static String _when(String? iso) {
    final d = Fmt.parse(iso);
    if (d == null) return '';
    return DateUtils.isSameDay(d, DateTime.now()) ? Fmt.time(iso) : '${Fmt.shortDate(d)}, ${Fmt.time(iso)}';
  }
}

/// The next accepted job: what, where, and "slide to start". The slide shows only for an accepted job, the state
/// in which the server offers Start work; the server still checks it.
class _NextJob extends ConsumerStatefulWidget {
  const _NextJob(this.c);
  final CaseSummary c;

  @override
  ConsumerState<_NextJob> createState() => _NextJobState();
}

class _NextJobState extends ConsumerState<_NextJob> {
  Future<void> _start() async {
    final c = widget.c;
    try {
      await runCaseAction(ref, c.id, (api) => api.start(c.id));
      if (!mounted) return;
      showToast(context, 'Work started. The clock is running.');
      context.push('/cases/${c.id}');
    } on ApiError catch (e) {
      if (mounted) showToast(context, e.message);
    }
  }

  @override
  Widget build(BuildContext context) {
    final c = widget.c;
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
                    Text(c.title.isEmpty ? c.serviceTypeName : c.title, maxLines: 2, overflow: TextOverflow.ellipsis, style: context.text.titleMedium),
                    Text(
                      '${c.location.buildingName} · ${c.location.roomName}',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: context.text.bodySmall,
                    ),
                  ],
                ),
              ),
              const SizedBox(width: Space.s),
              StatusPill(c.status),
            ],
          ),
          const SizedBox(height: Space.l),
          SlideAction(label: 'Slide to start work', onDone: _start),
        ],
      ),
    );
  }
}

/// The next 7 days: how many open jobs are planned on each day. Tapping a day lists its jobs in a sheet, so the home
/// screen does not repeat the deadline list.
class _WeekStrip extends StatelessWidget {
  const _WeekStrip({required this.cases});
  final List<CaseSummary> cases;

  @override
  Widget build(BuildContext context) {
    final colors = context.colors;
    final today = DateUtils.dateOnly(DateTime.now());
    final days = [for (var i = 0; i < 7; i++) today.add(Duration(days: i))];
    final open = cases.where((c) => !c.status.isFinal && c.status != CaseStatus.completed);
    List<CaseSummary> on(DateTime d) => open.where((c) {
          final start = Fmt.parse(c.plannedStartAt);
          final end = Fmt.parse(c.plannedEndAt) ?? start;
          if (start == null) return false;
          final s = DateUtils.dateOnly(start);
          final e = DateUtils.dateOnly(end!);
          return !d.isBefore(s) && !d.isAfter(e);
        }).toList();

    return AppCard(
      padding: const EdgeInsets.all(Space.s),
      child: Row(
        children: [
          for (var i = 0; i < 7; i++)
            Expanded(
              child: Builder(builder: (context) {
                final jobs = on(days[i]);
                final late = jobs.where(isOverdue).length;
                return Semantics(
                  button: jobs.isNotEmpty,
                  label: '${Fmt.shortDate(days[i])}, ${jobs.length} jobs',
                  excludeSemantics: true,
                  child: InkWell(
                    borderRadius: BorderRadius.circular(Radii.control),
                    onTap: jobs.isEmpty ? null : () => _showDay(context, days[i], jobs),
                    child: Container(
                      padding: const EdgeInsets.symmetric(vertical: Space.s),
                      decoration: BoxDecoration(
                        color: i == 0 ? colors.accentSoft : null,
                        borderRadius: BorderRadius.circular(Radii.control),
                      ),
                      child: Column(
                        children: [
                          Text(
                            i == 0 ? 'Today' : DateFormat('EEE', 'en_GB').format(days[i]),
                            style: context.text.labelSmall?.copyWith(
                              fontSize: 11,
                              color: i == 0 ? colors.accentInk : null,
                              fontWeight: i == 0 ? FontWeight.w700 : null,
                            ),
                          ),
                          const SizedBox(height: 2),
                          Text('${days[i].day}', style: context.text.titleMedium),
                          const SizedBox(height: 4),
                          SizedBox(
                            height: 5,
                            child: Row(
                              mainAxisAlignment: MainAxisAlignment.center,
                              children: [
                                for (var k = 0; k < jobs.length.clamp(0, 3); k++)
                                  Container(
                                    margin: const EdgeInsets.symmetric(horizontal: 1.5),
                                    width: 5,
                                    height: 5,
                                    decoration: BoxDecoration(
                                      color: k < late ? colors.negative : colors.accent,
                                      shape: BoxShape.circle,
                                    ),
                                  ),
                              ],
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                );
              }),
            ),
        ],
      ),
    );
  }

  void _showDay(BuildContext context, DateTime day, List<CaseSummary> jobs) {
    showAppSheet<void>(
      context,
      title: DateUtils.isSameDay(day, DateTime.now()) ? 'Planned today' : 'Planned ${Fmt.shortDate(day)}',
      builder: (sheet) => Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          for (final c in jobs)
            CaseTile(c: c, note: jobNote(c)),
        ],
      ),
    );
  }
}

class _RoundButton extends StatelessWidget {
  const _RoundButton({required this.glyph, required this.label, required this.onTap});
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
        shape: CircleBorder(side: BorderSide(color: c.border)),
        child: InkWell(
          customBorder: const CircleBorder(),
          onTap: onTap,
          child: SizedBox.square(dimension: 46, child: Center(child: AppIcon(glyph, size: 22, semanticLabel: label))),
        ),
      ),
    );
  }
}
