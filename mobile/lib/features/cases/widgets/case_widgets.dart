import 'package:flutter/material.dart';
import 'package:go_router/go_router.dart';

import '../../../app/theme.dart';
import '../../../core/format.dart';
import '../../../shared/app_icons.dart';
import '../../../shared/blocks.dart';
import '../../../shared/motion.dart';
import '../case_models.dart';
import '../sla.dart';

class StatusPill extends StatelessWidget {
  const StatusPill(this.status, {super.key});
  final CaseStatus status;

  @override
  Widget build(BuildContext context) => Pill(status.label, tone: status.tone);
}

/// The urgency as one word, only above Normal (web rule U4); Emergency in orange.
class UrgencyText extends StatelessWidget {
  const UrgencyText(this.urgency, {super.key, this.always = false});
  final Urgency urgency;
  final bool always;

  @override
  Widget build(BuildContext context) {
    if (!urgency.isRaised && !always) return const SizedBox.shrink();
    final c = context.colors;
    final color = switch (urgency) {
      Urgency.emergency => c.negative,
      Urgency.high => c.warning,
      _ => c.ink,
    };
    return Text(
      urgency.label,
      style: context.text.labelMedium?.copyWith(color: color, fontWeight: urgency.isRaised ? FontWeight.w700 : null),
    );
  }
}

/// Mono display code (CS-000123): the one place IBM Plex-style mono is used on the web (U8).
class CodeText extends StatelessWidget {
  const CodeText(this.code, {super.key, this.style});
  final String code;
  final TextStyle? style;

  @override
  Widget build(BuildContext context) => Text(
        code,
        style: (style ?? context.text.labelSmall)?.copyWith(
          fontFamily: 'monospace',
          fontFamilyFallback: const ['RobotoMono', 'Courier'],
          letterSpacing: 0,
        ),
      );
}

/// One case in a list: title, place, then code · status · the time that matters to this role.
class CaseTile extends StatelessWidget {
  const CaseTile({super.key, required this.c, required this.note, this.showTechnician = false});

  final CaseSummary c;

  /// The grey line under the title (e.g. "starts 27 Nov, 09:00 · due in 3 h").
  final String note;
  final bool showTechnician;

  @override
  Widget build(BuildContext context) {
    final colors = context.colors;
    final overdue = isOverdue(c);
    // A+ 01/12: fault icon, title, where + code, the note that matters; status on the right. The whole row opens it.
    return InkWell(
      onTap: () => context.push('/cases/${c.id}'),
      child: Padding(
        padding: const EdgeInsets.fromLTRB(Space.l - 2, Space.m, Space.l - 2, Space.m),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Padding(
              padding: const EdgeInsets.only(top: 2),
              child: FaultIcon(c.serviceTypeName, planned: c.isPreventive),
            ),
            const SizedBox(width: Space.m),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text(
                    c.title.isEmpty ? c.serviceTypeName : c.title,
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                    style: context.text.titleSmall,
                  ),
                  const SizedBox(height: 2),
                  Row(
                    children: [
                      CodeText(c.code, style: context.text.bodySmall),
                      Flexible(
                        child: Text(
                          ' · ${c.location.roomName} · ${c.location.buildingName}',
                          maxLines: 1,
                          overflow: TextOverflow.ellipsis,
                          style: context.text.bodySmall,
                        ),
                      ),
                    ],
                  ),
                  const SizedBox(height: 2),
                  Text(
                    [
                      if (showTechnician && c.technician != null) c.technician!.fullName,
                      note,
                    ].join(' · '),
                    maxLines: 2,
                    overflow: TextOverflow.ellipsis,
                    style: context.text.bodySmall?.copyWith(
                      color: overdue ? colors.negative : colors.muted,
                      fontWeight: overdue ? FontWeight.w600 : null,
                    ),
                  ),
                ],
              ),
            ),
            const SizedBox(width: Space.s),
            Column(
              crossAxisAlignment: CrossAxisAlignment.end,
              children: [
                StatusPill(c.status),
                if (c.urgency.isRaised) ...[const SizedBox(height: Space.xs), UrgencyText(c.urgency)],
              ],
            ),
          ],
        ),
      ),
    );
  }
}

/// The deadline line for a technician's job (meeting note 18/11: when it starts, then where the deadline stands).
String jobNote(CaseSummary c) {
  if (c.status == CaseStatus.completed || c.status == CaseStatus.closed) {
    final sla = slaOf(c);
    return [
      c.completedAt != null ? 'Fixed ${Fmt.relative(c.completedAt)}' : c.status.label,
      if (sla.state == SlaState.met) 'on time',
      if (sla.state == SlaState.late) 'late',
    ].join(' · ');
  }
  final parts = <String>[
    c.plannedStartAt != null ? 'starts ${Fmt.dateTime(c.plannedStartAt)}' : 'start not set',
  ];
  final sla = slaOf(c);
  if (sla.state == SlaState.overdue) {
    parts.add('overdue ${Fmt.duration(sla.remaining)}');
  } else if (c.dueAt != null && sla.state == SlaState.running) {
    parts.add('due in ${Fmt.duration(sla.remaining)}');
  } else if (c.expectedDueAt != null && c.dueAt == null) {
    parts.add('expected due ${Fmt.dateTime(c.expectedDueAt)}');
  } else if (c.isEmergencyFlow) {
    parts.add('emergency');
  }
  return parts.join(' · ');
}

/// The line under a customer's request: what happens next, in their words.
String requestNote(CaseSummary c) => switch (c.status) {
      CaseStatus.pending => 'Sent ${Fmt.relative(c.submittedAt)} · the staff will review it',
      CaseStatus.approved => c.technician == null ? 'A technician is being chosen' : 'Assigned to a technician',
      CaseStatus.accepted => 'The technician accepted it',
      CaseStatus.inProgress || CaseStatus.reopened => 'Being fixed',
      CaseStatus.onHold => 'Paused for now',
      CaseStatus.completed => 'Fixed — the building checks the work',
      CaseStatus.closed => c.completedAt != null ? 'Fixed ${Fmt.relative(c.completedAt)}' : 'Closed',
      CaseStatus.rejected => 'Rejected',
      CaseStatus.cancelled => 'Cancelled',
    };

/// The deadline as a bar: how much of the SLA window is used (blue), orange once overdue.
class SlaBar extends StatelessWidget {
  const SlaBar(this.c, {super.key});
  final CaseSummary c;

  @override
  Widget build(BuildContext context) {
    final colors = context.colors;
    final sla = slaOf(c);
    final (String headline, String sub) = switch (sla.state) {
      SlaState.waiting => (
          'Not started',
          c.expectedDueAt != null
              ? 'Expected due ${Fmt.dateTime(c.expectedDueAt)} if work starts as planned'
              : 'The clock starts when the technician starts work',
        ),
      SlaState.running => ('${Fmt.duration(sla.remaining)} left', 'Due ${Fmt.dateTime(c.dueAt)}'),
      SlaState.overdue => ('${Fmt.duration(sla.remaining)} overdue', 'Was due ${Fmt.dateTime(c.dueAt)}'),
      SlaState.met => ('On time', 'Fixed ${Fmt.duration(sla.remaining)} before the deadline'),
      SlaState.late => ('Late', 'Fixed ${Fmt.duration(sla.remaining)} after the deadline'),
      SlaState.none => ('No deadline', 'This case is ${c.status.label.toLowerCase()}'),
    };
    final bad = sla.state == SlaState.overdue || sla.state == SlaState.late;
    return Padding(
      padding: const EdgeInsets.all(Space.l),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text('Deadline', style: context.text.labelMedium),
          const SizedBox(height: Space.xs),
          Text(
            headline,
            style: context.text.titleLarge?.copyWith(
              color: bad ? colors.negative : colors.ink,
              fontFeatures: const [FontFeature.tabularFigures()],
            ),
          ),
          Text(sub, style: context.text.bodySmall),
          if (sla.state != SlaState.waiting && sla.state != SlaState.none) ...[
            const SizedBox(height: Space.m),
            ClipRRect(
              borderRadius: BorderRadius.circular(4),
              child: LinearProgressIndicator(
                value: sla.used,
                minHeight: 6,
                backgroundColor: colors.raised,
                color: bad ? colors.negative : colors.accent,
              ),
            ),
          ],
        ],
      ),
    );
  }
}

/// Customer: one request as a five-step track, like a parcel (web CustomerViz).
class RequestTrack extends StatelessWidget {
  const RequestTrack(this.c, {super.key});
  final CaseSummary c;

  static const steps = ['Reported', 'Approved', 'Work started', 'Fixed', 'Closed'];

  static int stepOf(CaseStatus s) => switch (s) {
        CaseStatus.pending => 0,
        CaseStatus.approved || CaseStatus.accepted => 1,
        CaseStatus.inProgress || CaseStatus.reopened || CaseStatus.onHold => 2,
        CaseStatus.completed => 3,
        _ => 4,
      };

  /// Short names under the dots (A+); [steps] stays the long form for TalkBack and notes.
  static const labels = ['Reported', 'Approved', 'Working', 'Fixed', 'Closed'];

  @override
  Widget build(BuildContext context) {
    final colors = context.colors;
    final step = stepOf(c.status);
    final finished = c.status == CaseStatus.closed;
    return Semantics(
      label: 'Step ${step + 1} of 5: ${steps[step]}',
      excludeSemantics: true,
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          SizedBox(
            height: 16,
            child: Row(
              children: [
                for (var i = 0; i < steps.length; i++) ...[
                  if (i == step && !finished)
                    PulseDot(size: 14, color: colors.accent)
                  else
                    Container(
                      width: 12,
                      height: 12,
                      decoration: BoxDecoration(shape: BoxShape.circle, color: i <= step ? colors.accent : colors.border),
                    ),
                  if (i < steps.length - 1)
                    Expanded(child: Container(height: 3, color: i < step ? colors.accent : colors.border)),
                ],
              ],
            ),
          ),
          const SizedBox(height: Space.s),
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              for (var i = 0; i < labels.length; i++)
                Text(
                  labels[i],
                  style: context.text.labelSmall?.copyWith(
                    fontSize: 11,
                    color: i == step ? colors.accentInk : colors.faint,
                    fontWeight: i == step ? FontWeight.w700 : FontWeight.w500,
                  ),
                ),
            ],
          ),
        ],
      ),
    );
  }
}

/// A small figure tile for the home screens.
class StatTile extends StatelessWidget {
  const StatTile({super.key, required this.label, required this.value, required this.hint, this.highlight = false, this.onTap});

  final String label;
  final int value;
  final String hint;

  /// Blue number = work waiting for me (web rule U3).
  final bool highlight;
  final VoidCallback? onTap;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return Material(
      color: c.surface,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(Radii.card),
        side: BorderSide(color: c.border),
      ),
      child: InkWell(
        borderRadius: BorderRadius.circular(Radii.card),
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(Space.m + 2),
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(label, style: context.text.labelMedium, maxLines: 1, overflow: TextOverflow.ellipsis),
              const SizedBox(height: Space.xs),
              Text(
                '$value',
                style: context.text.displaySmall?.copyWith(
                  fontSize: 28,
                  color: highlight && value > 0 ? c.accent : c.ink,
                  fontFeatures: const [FontFeature.tabularFigures()],
                ),
              ),
              Text(hint, style: context.text.bodySmall, maxLines: 1, overflow: TextOverflow.ellipsis),
            ],
          ),
        ),
      ),
    );
  }
}

/// Two-by-two grid of [StatTile]s.
class StatGrid extends StatelessWidget {
  const StatGrid({super.key, required this.tiles});
  final List<StatTile> tiles;

  @override
  Widget build(BuildContext context) {
    return Padding(
      padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.xl),
      child: Column(
        children: [
          for (var i = 0; i < tiles.length; i += 2) ...[
            if (i > 0) const SizedBox(height: Space.m),
            IntrinsicHeight(
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Expanded(child: tiles[i]),
                  const SizedBox(width: Space.m),
                  Expanded(child: i + 1 < tiles.length ? tiles[i + 1] : const SizedBox()),
                ],
              ),
            ),
          ],
        ],
      ),
    );
  }
}
