import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../app/theme.dart';
import '../../../core/api_error.dart';
import '../../../core/format.dart';
import '../../../shared/app_icons.dart';
import '../../../shared/blocks.dart';
import '../../../shared/buttons.dart';
import '../../../shared/hero_band.dart';
import '../../../shared/motion.dart';
import '../../../shared/page.dart';
import '../../../shared/photo_picker.dart';
import '../../auth/auth_controller.dart';
import '../../auth/auth_models.dart';
import '../case_models.dart';
import '../cases_api.dart';
import '../widgets/case_sheets.dart';
import '../widgets/case_widgets.dart';

/// COM-08 Case detail; for the technician also TEC-03 (work order). "Where is this case, who has it, is it on
/// time?" The buttons come from the server (allowedActions): one main action pinned at the bottom, the rest in a sheet.
class CaseDetailPage extends ConsumerStatefulWidget {
  const CaseDetailPage({super.key, required this.id});
  final int id;

  @override
  ConsumerState<CaseDetailPage> createState() => _CaseDetailPageState();
}

class _CaseDetailPageState extends ConsumerState<CaseDetailPage> {
  bool _busy = false;

  /// The task opened in place (A+ 01/12): its quick result buttons show under it.
  int? _openTask;

  @override
  Widget build(BuildContext context) {
    final query = ref.watch(caseDetailProvider(widget.id));
    final user = ref.watch(currentUserProvider);
    // No longer this user's case (a technician declined it or was replaced): not the old copy with its buttons.
    final error = query.error;
    final gone = error is ApiError && error.status == 404;
    final c = gone ? null : query.value;

    return Scaffold(
      appBar: AppBar(
        title: c == null ? const Text('Case') : CodeText(c.code, style: context.text.titleMedium?.copyWith(color: context.colors.heroInk)),
        // No glow here: the band under the bar would cut it in two.
        flexibleSpace: const HeroBackdrop(glow: false),
      ),
      body: switch (query) {
        AsyncValue(value: final CaseDetail c) when !gone => RefreshIndicator(
            onRefresh: () => ref.refresh(caseDetailProvider(widget.id).future),
            child: _body(context, c, user.role, user.id),
          ),
        AsyncValue(:final error?) => ListView(
            children: [
              const SizedBox(height: Space.l),
              ErrorBlock(
                message: error is ApiError && error.status == 404 ? 'This case does not exist or is not yours.' : '$error',
                onRetry: () => ref.invalidate(caseDetailProvider(widget.id)),
              ),
            ],
          ),
        _ => ListView(children: const [SizedBox(height: Space.l), LoadingBlock(rows: 4)]),
      },
      bottomNavigationBar: c == null ? null : _actionBar(context, c, user.role),
    );
  }

  // ---------------------------------------------------------------------------
  // Content
  // ---------------------------------------------------------------------------

  Widget _body(BuildContext context, CaseDetail c, Role role, int me) {
    final colors = context.colors;
    final isCustomer = role == Role.customer;
    // The last real status change: an update row (same status, e.g. a reassign, Leader 09/12) is not the reopen reason.
    final last = c.history.where((h) => h.from != h.to).lastOrNull;
    final place = [
      c.location.roomName,
      if (c.asset != null) c.asset!.name,
      if (c.isPreventive) 'Planned maintenance' else c.serviceTypeName.split(' · ').last,
    ].join(' · ');

    // A+ 01/12. Customer: header, progress timeline (done steps with who and when, the next ones in grey), the
    // problem, deadline, people. Technician: header, tasks, work, problem, deadline, people, history.
    return ListView(
      physics: const AlwaysScrollableScrollPhysics(parent: BouncingScrollPhysics()),
      padding: const EdgeInsets.only(bottom: Space.xxl),
      children: [
        // Direction 3 (01/12): status, title and place on the navy band under the app bar.
        HeroBand(
          gridShift: MediaQuery.paddingOf(context).top + kToolbarHeight,
          glow: false,
          padding: const EdgeInsets.fromLTRB(Space.gutter + Space.xs, Space.xs, Space.gutter, Space.xl),
          child: SizedBox(
            width: double.infinity,
            child: Column(
              crossAxisAlignment: CrossAxisAlignment.start,
              children: [
                Wrap(
                  spacing: Space.s,
                  runSpacing: Space.xs,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  children: [
                    StatusPill(c.status),
                    if (c.isPreventive) const Pill('Planned', tone: Tone.neutral, dot: false),
                    if (c.urgency.isRaised) Pill(c.urgency.label, tone: c.urgency == Urgency.emergency ? Tone.negative : Tone.warning),
                  ],
                ),
                const SizedBox(height: Space.m - 2),
                Text(
                  c.title.isEmpty ? c.serviceTypeName : c.title,
                  style: context.text.titleLarge?.copyWith(fontSize: 24, letterSpacing: -0.4, color: colors.heroInk),
                ),
                const SizedBox(height: 2),
                Text(place, style: context.text.bodyMedium?.copyWith(color: colors.heroMuted)),
              ],
            ),
          ),
        ),
        const SizedBox(height: Space.xl),

        ..._banners(context, c, role, last),

        if (isCustomer) _timeline(context, c, upcoming: true),
        // The technician's work comes first: it is what they open the case for.
        if (!isCustomer && c.tasks.isNotEmpty) _tasks(context, c, role),
        if (!isCustomer) _work(context, c, me),
        ...[
          Section(
            title: c.isPreventive ? 'Work order' : 'Problem',
            trailing: Text('${c.isPreventive ? 'Made' : 'Reported'} ${Fmt.relative(c.submittedAt)}'),
            children: [
              if (c.description.isNotEmpty)
                Padding(
                  padding: const EdgeInsets.all(Space.l),
                  child: Text(c.description, style: context.text.bodyMedium),
                ),
              InfoRow(label: 'Location', value: c.location.roomName, sub: '${c.location.buildingName} · ${c.location.floorName}'),
              InfoRow(
                label: 'Asset',
                value: c.asset?.name ?? '—',
                sub: c.asset == null ? null : '${c.asset!.code} · ${c.asset!.typeName}',
              ),
              if (c.photos.isNotEmpty)
                Padding(
                  padding: const EdgeInsets.all(Space.l),
                  child: PhotoGallery(urls: c.photos.map((p) => p.url).toList()),
                ),
            ],
          ),
          Section(children: [SlaBar(c)]),
          _people(context, c, role),
          if (!isCustomer && c.assessment != null)
            Section(
              title: 'Asked for an outside party',
              trailing: Text(Fmt.dateTime(c.assessment!.assessedAt)),
              children: [
                InfoRow(label: 'What is wrong', value: c.assessment!.condition),
                InfoRow(label: 'Why', value: c.assessment!.cause),
              ],
            ),
          if (c.rating != null)
            Section(
              title: 'Rating',
              trailing: Text(Fmt.date(c.rating!.ratedAt)),
              padded: true,
              children: [
                Row(
                  children: [
                    for (var i = 1; i <= 5; i++)
                      // Filled star: the free Hugeicons set has no filled style, so this one stays Material.
                      i <= c.rating!.stars
                          ? Icon(Icons.star_rounded, color: colors.accent, size: 24)
                          : AppIcon(AppIcons.star, color: colors.faint, size: 22),
                  ],
                ),
                if ((c.rating!.comment ?? '').isNotEmpty) ...[
                  const SizedBox(height: Space.s),
                  Text(c.rating!.comment!, style: context.text.bodyMedium),
                ],
              ],
            ),
        ],
        if (!isCustomer) _timeline(context, c, upcoming: false),
      ],
    );
  }

  List<Widget> _banners(BuildContext context, CaseDetail c, Role role, StatusChange? last) {
    final isCustomer = role == Role.customer;
    Widget open(CaseRef ref) => Align(
          alignment: Alignment.centerLeft,
          child: SecondaryButton(label: 'Open ${ref.code}', expand: false, onPressed: () => context.push('/cases/${ref.id}')),
        );
    return [
      if (c.previousCase != null)
        InfoBanner(
          'Continues ${c.previousCase!.code}, where the previous technician\'s finished tasks stay.',
          action: open(c.previousCase!),
        ),
      if (c.nextCase != null)
        InfoBanner('Given to another technician: the work continues in ${c.nextCase!.code}.', action: open(c.nextCase!)),
      if (c.duplicateOf != null)
        InfoBanner(
          'This request repeats ${c.duplicateOf!.code}. It is kept for reference and is not counted in any figure.',
          action: open(c.duplicateOf!),
        ),
      if (c.emergency?.mergedInto != null && c.duplicateOf == null)
        InfoBanner(
          isCustomer
              ? 'Same incident as ${c.emergency!.mergedInto!.code}: it is being handled there and you will be told when it is fixed.'
              : 'Same incident as ${c.emergency!.mergedInto!.code}: this report was merged into it.',
          action: open(c.emergency!.mergedInto!),
        ),
      if (c.isEmergencyFlow && isCustomer && !c.status.isFinal)
        const InfoBanner(
          'If anyone is in danger, call 114 (fire) or 115 (ambulance) and the building hotline first. '
          'The building staff were alerted the moment you reported.',
          tone: BannerTone.danger,
        ),
      if (c.isEmergencyFlow && !isCustomer && !c.status.isFinal)
        const InfoBanner('Emergency: the clock runs 24/7 from the report.', tone: BannerTone.danger),
      if (c.status == CaseStatus.rejected && last?.reason != null)
        InfoBanner(
          'Rejected by ${last!.by?.fullName ?? 'the staff'}: ${last.reason}',
          action: isCustomer
              ? Align(
                  alignment: Alignment.centerLeft,
                  child: SecondaryButton(
                    label: 'Submit again',
                    expand: false,
                    onPressed: () => context.push('/requests/new?from=${c.id}'),
                  ),
                )
              : null,
        ),
      if (c.status == CaseStatus.onHold && c.holdReason != null)
        InfoBanner('On hold: ${c.holdReason!.label}.'),
      if (c.notFixedReason != null)
        InfoBanner(
          isCustomer
              ? 'You said it is still not fixed (${Fmt.dateTime(c.notFixedAt)}). The building staff decide whether to reopen it.'
              : 'The customer says it is still not fixed (${Fmt.dateTime(c.notFixedAt)}): “${c.notFixedReason}”',
          tone: BannerTone.notice,
        ),
      if (c.status == CaseStatus.reopened && last?.reason != null)
        InfoBanner('Reopened by ${last!.by?.fullName ?? 'the staff'}: ${last.reason}', tone: BannerTone.danger),
    ];
  }

  /// The checklist (A+ 01/12): a bar per task coloured by result, then the tasks. Tapping a task that is not done
  /// opens it in place with quick results (Successful / N/A save at once, Fail opens the full sheet, which asks what
  /// is wrong and a photo); a done task opens the full sheet to change it.
  Widget _tasks(BuildContext context, CaseDetail c, Role role) {
    final colors = context.colors;
    final canUpdate = c.can(CaseAction.updateTask);
    final hours = c.workedHours != null || c.clockStartedAt != null ? c.workedHoursAt(DateTime.now()) : null;
    Color barOf(TaskStatus s) => switch (s) {
          TaskStatus.pass => colors.positive,
          TaskStatus.fail => colors.negative,
          TaskStatus.notApplicable => colors.faint,
          TaskStatus.moved => colors.warning,
          _ => colors.border,
        };
    return Section(
      title: c.isPreventive ? 'Checklist' : 'Tasks',
      trailing: Text([c.taskProgress, if (hours != null) '${hours.toStringAsFixed(1)} h worked'].join(' · ')),
      footer: canUpdate
          ? 'Tap a task to record its result.'
          : (c.status == CaseStatus.accepted ? 'Start the work to update the tasks.' : null),
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(Space.l, Space.l, Space.l, Space.s),
          child: Row(
            children: [
              for (var i = 0; i < c.tasks.length; i++) ...[
                if (i > 0) const SizedBox(width: 4),
                Expanded(
                  child: AnimatedContainer(
                    duration: Motion.off(context) ? Duration.zero : Motion.medium,
                    height: 6,
                    decoration: BoxDecoration(color: barOf(c.tasks[i].status), borderRadius: BorderRadius.circular(3)),
                  ),
                ),
              ],
            ],
          ),
        ),
        for (final t in c.tasks)
          InkWell(
            onTap: canUpdate && !t.byOutsideParty
                ? () => t.status.isDone
                    ? showTaskSheet(context, c, t)
                    : setState(() => _openTask = _openTask == t.id ? null : t.id)
                : null,
            child: Padding(
              padding: const EdgeInsets.fromLTRB(Space.l, Space.m, Space.l, Space.m),
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  _TaskMark(t.status),
                  const SizedBox(width: Space.m),
                  Expanded(
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text(t.name, style: context.text.titleSmall),
                        if (t.description != null) Text(t.description!, style: context.text.bodySmall),
                        Text(
                          [
                            t.status.label,
                            if (t.byOutsideParty) 'outside party',
                            if (t.doneAt != null) Fmt.dateTime(t.doneAt),
                            if (t.notes.isNotEmpty) '${t.notes.length} ${t.notes.length == 1 ? 'note' : 'notes'}',
                            if (t.photos.isNotEmpty) '${t.photos.length} ${t.photos.length == 1 ? 'photo' : 'photos'}',
                          ].join(' · '),
                          style: context.text.bodySmall,
                        ),
                        if (t.notes.isNotEmpty) ...[
                          const SizedBox(height: Space.xs),
                          Text('“${t.notes.last.note}”', style: context.text.bodySmall?.copyWith(color: colors.ink)),
                        ],
                        if (t.photos.isNotEmpty) ...[
                          const SizedBox(height: Space.s),
                          PhotoGallery(urls: t.photos.map((p) => p.url).toList(), captions: t.photos.map((p) => p.caption).toList()),
                        ],
                        // Leader 09/12: a technician cannot open the repair case until the staff choose them (404),
                        // so they get the code only; it shows in their work orders once it is theirs.
                        if (t.repairCase != null && role == Role.technician)
                          Padding(
                            padding: const EdgeInsets.only(top: Space.s),
                            child: Text(
                              'Repair case ${t.repairCase!.code} was made: the staff will choose a technician.',
                              style: context.text.bodySmall?.copyWith(color: context.colors.muted),
                            ),
                          )
                        else if (t.repairCase != null)
                          TextButton(
                            style: TextButton.styleFrom(padding: EdgeInsets.zero),
                            onPressed: () => context.push('/cases/${t.repairCase!.id}'),
                            child: Text('Repair case ${t.repairCase!.code}'),
                          ),
                        AnimatedSize(
                          duration: Motion.off(context) ? Duration.zero : Motion.medium,
                          curve: Motion.curve,
                          alignment: Alignment.topCenter,
                          child: _openTask == t.id && canUpdate && !t.status.isDone
                              ? _quickResult(context, c, t)
                              : const SizedBox(width: double.infinity),
                        ),
                      ],
                    ),
                  ),
                ],
              ),
            ),
          ),
      ],
    );
  }

  Widget _quickResult(BuildContext context, CaseDetail c, CaseTask t) {
    Future<void> save(TaskStatus status) async {
      setState(() => _openTask = null);
      await _direct(
        (api) => api.updateTask(c.id, t.id, status: status, note: null, photos: const [], failAction: null, dangerous: false),
        'Task saved: ${status.label}.',
      );
    }

    return Padding(
      padding: const EdgeInsets.only(top: Space.m),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Row(
            children: [
              Expanded(flex: 4, child: _ResultButton(label: 'Successful', glyph: AppIcons.check, tone: Tone.positive, onTap: _busy ? null : () => save(TaskStatus.pass))),
              const SizedBox(width: Space.s - 2),
              Expanded(
                flex: 3,
                child: _ResultButton(
                  label: 'Fail',
                  glyph: AppIcons.cross,
                  tone: Tone.negative,
                  onTap: _busy ? null : () => showTaskSheet(context, c, t, initial: TaskStatus.fail),
                ),
              ),
              const SizedBox(width: Space.s - 2),
              Expanded(flex: 3, child: _ResultButton(label: 'N/A', glyph: AppIcons.notApplicable, tone: Tone.neutral, onTap: _busy ? null : () => save(TaskStatus.notApplicable))),
            ],
          ),
          Align(
            alignment: Alignment.centerLeft,
            child: TextButton.icon(
              style: TextButton.styleFrom(padding: EdgeInsets.zero, textStyle: context.text.bodyMedium?.copyWith(fontWeight: FontWeight.w600)),
              onPressed: _busy ? null : () => showTaskSheet(context, c, t),
              icon: const AppIcon(AppIcons.camera, size: 18),
              label: const Text('Add a note or photos'),
            ),
          ),
        ],
      ),
    );
  }

  /// The case's story, oldest first (A+): done steps with when and who, the current one breathing; for the customer
  /// the steps still to come follow in grey.
  Widget _timeline(BuildContext context, CaseDetail c, {required bool upcoming}) {
    final colors = context.colors;
    String name(CaseStatus s) => switch (s) {
          CaseStatus.pending => c.isPreventive ? 'Made from the plan' : 'Reported',
          CaseStatus.approved => 'Approved',
          CaseStatus.accepted => 'Technician accepted',
          CaseStatus.inProgress => 'Work started',
          CaseStatus.onHold => 'Put on hold',
          CaseStatus.completed => 'Fixed',
          CaseStatus.closed => 'Closed',
          CaseStatus.reopened => 'Reopened',
          CaseStatus.rejected => 'Rejected',
          CaseStatus.cancelled => 'Cancelled',
        };
    final step = RequestTrack.stepOf(c.status);
    final next = !upcoming || c.status.isFinal
        ? const <String>[]
        : [
            if (step < 1) 'Approved by the building',
            if (step < 2) 'Work started',
            if (step < 3) 'Fixed',
            'Closed after the building checks',
          ];
    final rows = c.history;
    final total = rows.length + next.length;
    Widget rail(int i, Widget dot) => SizedBox(
          width: 22,
          child: Column(
            children: [
              const SizedBox(height: 3),
              dot,
              if (i < total - 1)
                Expanded(child: Container(width: 2, color: i < rows.length - 1 ? colors.accent : colors.border)),
            ],
          ),
        );

    return Section(
      title: upcoming ? 'Progress' : 'History',
      trailing: upcoming ? null : Text('${rows.length} ${rows.length == 1 ? 'change' : 'changes'}'),
      padded: true,
      children: [
        for (var i = 0; i < rows.length; i++)
          IntrinsicHeight(
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                rail(
                  i,
                  i == rows.length - 1 && !c.status.isFinal
                      ? PulseDot(size: 14, color: colors.accent)
                      : Container(width: 12, height: 12, decoration: BoxDecoration(color: colors.accent, shape: BoxShape.circle)),
                ),
                const SizedBox(width: Space.m - 2),
                Expanded(
                  child: Padding(
                    padding: const EdgeInsets.only(bottom: Space.l),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Row(
                          crossAxisAlignment: CrossAxisAlignment.start,
                          children: [
                            Expanded(
                              child: Text(
                                // Leader 09/12: a reassign before anyone took the work keeps the status (API ReassignedPrefix).
                                rows[i].from == rows[i].to && (rows[i].reason?.startsWith('Reassigned to ') ?? false)
                                    ? 'Technician changed'
                                    : name(rows[i].to),
                                style: context.text.titleSmall?.copyWith(
                                  color: i == rows.length - 1 && !c.status.isFinal ? colors.accentInk : null,
                                ),
                              ),
                            ),
                            Text(Fmt.dateTime(rows[i].at), style: context.text.labelSmall),
                          ],
                        ),
                        if (rows[i].by != null)
                          Text(
                            rows[i].to == CaseStatus.pending && rows[i].by!.id == c.requester?.id ? 'by you' : rows[i].by!.fullName,
                            style: context.text.bodySmall,
                          ),
                        if (rows[i].reason != null) ...[
                          const SizedBox(height: 2),
                          Text(rows[i].reason!, style: context.text.bodyMedium),
                        ],
                      ],
                    ),
                  ),
                ),
              ],
            ),
          ),
        for (var k = 0; k < next.length; k++)
          IntrinsicHeight(
            child: Row(
              crossAxisAlignment: CrossAxisAlignment.stretch,
              children: [
                rail(rows.length + k, Container(width: 12, height: 12, decoration: BoxDecoration(color: colors.border, shape: BoxShape.circle))),
                const SizedBox(width: Space.m - 2),
                Expanded(
                  child: Padding(
                    padding: EdgeInsets.only(bottom: k == next.length - 1 ? 0 : Space.l),
                    child: Text(next[k], style: context.text.bodyMedium?.copyWith(color: colors.faint)),
                  ),
                ),
              ],
            ),
          ),
      ],
    );
  }

  /// Hours and costs (technician only; the customer does not see them, meeting 07/11).
  Widget _work(BuildContext context, CaseDetail c, int me) {
    final costs = c.costs ?? const <Cost>[];
    final showHours = c.workedHours != null || c.clockStartedAt != null || c.can(CaseAction.logHours);
    if (!showHours && costs.isEmpty && !c.can(CaseAction.addCost)) return const SizedBox.shrink();
    return Section(
      title: 'Work',
      trailing: costs.isEmpty ? null : Text(Fmt.vnd(c.totalCost ?? 0)),
      children: [
        if (showHours)
          InfoRow(
            label: 'Work hours',
            value: '${c.workedHoursAt(DateTime.now()).toStringAsFixed(2)} h',
            sub: c.clockStartedAt != null ? 'The clock is running' : 'The clock is stopped',
            onTap: c.can(CaseAction.logHours) ? () => showHoursSheet(context, c) : null,
          ),
        for (final x in costs)
          InfoRow(
            label: Fmt.vnd(x.amount),
            value: x.name,
            sub: [
              if (x.description != null) x.description!,
              if (x.receiptCode != null) 'Receipt ${x.receiptCode}',
              if (x.receiptUrl != null) 'photo',
            ].join(' · '),
            onTap: c.can(CaseAction.editOwnCost) && x.addedById == me ? () => showCostSheet(context, c.id, cost: x) : null,
          ),
        if (c.can(CaseAction.addCost))
          ListTile(
            leading: AppIcon(AppIcons.add, color: context.colors.accent),
            title: Text('Add a cost', style: context.text.bodyMedium?.copyWith(color: context.colors.accent)),
            onTap: () => showCostSheet(context, c.id),
          ),
      ],
    );
  }

  Widget _people(BuildContext context, CaseDetail c, Role role) {
    return Section(
      title: 'People',
      children: [
        InfoRow(
          label: c.isPreventive ? 'Made by' : 'Reported by',
          value: c.isPreventive ? 'Maintenance plan' : (c.requester?.fullName ?? '—'),
        ),
        InfoRow(label: 'Staff', value: c.staff?.fullName ?? '—'),
        InfoRow(label: 'Technician', value: c.technician?.fullName ?? '—'),
        InfoRow(label: 'Urgency', value: c.urgency.label, valueWidget: UrgencyText(c.urgency, always: true)),
        if (c.plannedStartAt != null || c.plannedEndAt != null)
          InfoRow(
            label: 'Planned',
            value: c.plannedStartAt != null ? 'from ${Fmt.dateTime(c.plannedStartAt)}' : '—',
            sub: c.plannedEndAt != null ? 'to ${Fmt.dateTime(c.plannedEndAt)}' : null,
          ),
        if (c.followers.isNotEmpty)
          InfoRow(label: 'Also followed by', value: c.followers.map((f) => f.fullName).join(', ')),
      ],
    );
  }

  // ---------------------------------------------------------------------------
  // Actions: one main button, the others behind "More"
  // ---------------------------------------------------------------------------

  Future<void> _direct(Future<CaseDetail> Function(CasesApi api) call, String done) async {
    setState(() => _busy = true);
    try {
      await runCaseAction(ref, widget.id, call);
      HapticFeedback.mediumImpact();
      if (mounted) showToast(context, done);
    } on ApiError catch (e) {
      if (mounted) showToast(context, e.message);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Widget? _actionBar(BuildContext context, CaseDetail c, Role role) {
    final id = c.id;
    final cancel = _Act('Cancel request', AppIcons.close, danger: true, () {
      showReasonSheet(
        context,
        caseId: id,
        title: 'Cancel request',
        description: 'You can cancel while the request is still waiting for review.',
        label: 'Reason',
        placeholder: 'e.g. It works again, the breaker was off.',
        confirm: 'Cancel request',
        done: 'Request cancelled.',
        action: (api, r) => api.cancel(id, r),
      );
    });
    final notFixed = _Act('Still not fixed', AppIcons.warning, () {
      showReasonSheet(
        context,
        caseId: id,
        title: 'Still not fixed',
        description: 'The staff of the building decide whether to reopen the case. You can do this within 7 days of closing.',
        label: 'What is still wrong?',
        placeholder: 'e.g. The AC blows warm air again since this morning.',
        confirm: 'Send',
        done: 'Sent to the building staff.',
        action: (api, r) => api.reportNotFixed(id, r),
      );
    });
    final decline = _Act('Decline job', AppIcons.crossCircle, danger: true, () {
      showReasonSheet(
        context,
        caseId: id,
        title: 'Decline job',
        description: 'The case goes back to the staff. Declines and reasons are visible to the manager.',
        label: 'Why can\'t you take it?',
        placeholder: 'e.g. Not my specialty / already fully booked today',
        confirm: 'Decline',
        done: 'Job declined.',
        action: (api, r) => api.decline(id, r),
      );
    });

    _Act? primary;
    final more = <_Act>[];
    if (role == Role.customer) {
      if (c.can(CaseAction.rate)) primary = _Act('Rate the service', AppIcons.star, () => showRateSheet(context, id));
      if (c.can(CaseAction.reportNotFixed)) more.add(notFixed);
      if (c.can(CaseAction.cancel)) more.add(cancel);
    } else {
      if (c.can(CaseAction.accept)) {
        primary = _Act('Accept job', AppIcons.check, () => _direct((api) => api.accept(id), 'Job accepted.'));
      } else if (c.can(CaseAction.start)) {
        primary = _Act('Start work', AppIcons.play, () => _direct((api) => api.start(id), 'Work started. The clock is running.'));
      } else if (c.can(CaseAction.resume)) {
        primary = _Act('Continue work', AppIcons.play, () => _direct((api) => api.resume(id), 'Work continues.'));
      } else if (c.can(CaseAction.complete)) {
        primary = _Act('Mark completed', AppIcons.done, () => showCompleteSheet(context, c));
      }
      if (c.can(CaseAction.decline)) more.add(decline);
      if (c.can(CaseAction.hold)) {
        more.add(_Act('Put on hold', AppIcons.pause, () => _direct((api) => api.hold(id), 'On hold. The clock stopped.')));
      }
      // Work hours and costs are rows of the Work section, not buttons here.
      if (c.can(CaseAction.requestDecision)) {
        more.add(_Act('Needs outside party', AppIcons.handshake, () => showRequestDecisionSheet(context, id)));
      }
    }
    if (primary == null && more.isEmpty) return null;

    void openMore() => showModalBottomSheet<void>(
          context: context,
          builder: (ctx) => SafeArea(
            child: Padding(
              padding: const EdgeInsets.only(bottom: Space.s),
              child: Column(
                mainAxisSize: MainAxisSize.min,
                children: [
                  for (final a in more)
                    ListTile(
                      leading: AppIcon(a.icon, color: a.danger ? ctx.colors.negative : ctx.colors.ink),
                      title: Text(a.label, style: TextStyle(color: a.danger ? ctx.colors.negative : null)),
                      onTap: () {
                        Navigator.pop(ctx);
                        a.run();
                      },
                    ),
                ],
              ),
            ),
          ),
        );

    return BottomBar(
      child: Row(
        children: [
          if (more.isNotEmpty && primary != null) ...[
            SizedBox(
              width: 56,
              height: 52,
              child: OutlinedButton(
                style: OutlinedButton.styleFrom(padding: EdgeInsets.zero, minimumSize: const Size(52, 52)),
                onPressed: _busy ? null : openMore,
                child: const AppIcon(AppIcons.more, semanticLabel: 'More actions'),
              ),
            ),
            const SizedBox(width: Space.m),
          ],
          Expanded(
            child: primary != null
                ? PrimaryButton(label: primary.label, icon: primary.icon, loading: _busy, onPressed: primary.run)
                : more.length == 1
                    ? SecondaryButton(label: more.first.label, icon: more.first.icon, danger: more.first.danger, onPressed: more.first.run)
                    : SecondaryButton(label: 'Actions', icon: AppIcons.more, onPressed: openMore),
          ),
        ],
      ),
    );
  }
}

class _Act {
  _Act(this.label, this.icon, this.run, {this.danger = false});
  final String label;
  final Glyph icon;
  final VoidCallback run;
  final bool danger;
}

/// The result of a task as a round mark: tick, cross, dash, or an empty ring while it waits.
class _TaskMark extends StatelessWidget {
  const _TaskMark(this.status);
  final TaskStatus status;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final (Color? fill, Glyph? glyph) = switch (status) {
      TaskStatus.pass => (c.positive, AppIcons.check),
      TaskStatus.fail => (c.negative, AppIcons.cross),
      TaskStatus.notApplicable => (c.faint, AppIcons.remove),
      TaskStatus.moved => (c.warning, AppIcons.forward),
      _ => (null, null),
    };
    return Container(
      width: 24,
      height: 24,
      margin: const EdgeInsets.only(top: 1),
      decoration: BoxDecoration(
        shape: BoxShape.circle,
        color: fill,
        border: fill == null ? Border.all(color: c.border, width: 2) : null,
      ),
      alignment: Alignment.center,
      child: glyph == null ? null : AppIcon(glyph, size: 14, strokeWidth: 2.6, color: c.surface),
    );
  }
}

/// One quick task result: a soft button in the result's tone.
class _ResultButton extends StatelessWidget {
  const _ResultButton({required this.label, required this.glyph, required this.tone, required this.onTap});
  final String label;
  final Glyph glyph;
  final Tone tone;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final p = context.colors.pills[tone]!;
    return Material(
      color: p.bg,
      borderRadius: BorderRadius.circular(Radii.control),
      child: InkWell(
        borderRadius: BorderRadius.circular(Radii.control),
        onTap: onTap,
        child: SizedBox(
          height: 48,
          child: Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AppIcon(glyph, size: 17, strokeWidth: 2.2, color: p.ink),
              const SizedBox(width: 5),
              Flexible(
                child: Text(label, maxLines: 1, overflow: TextOverflow.ellipsis, style: context.text.labelLarge?.copyWith(fontSize: 14, color: p.ink)),
              ),
            ],
          ),
        ),
      ),
    );
  }
}
