import 'dart:math' as math;

import 'case_models.dart';

/*
 * The SLA clock of a case (N8, N16), same rules as the web's features/cases/sla.ts. It starts when the technician
 * starts work and runs to the deadline = start + the urgency's SLA hours; it starts over after a reopen.
 */

enum SlaState {
  /// Work has not started: the clock has not started.
  waiting,

  /// Clock running, deadline ahead.
  running,

  /// Clock running, deadline passed — the one orange mark on the case.
  overdue,

  /// Reported done before the deadline.
  met,

  /// Reported done after the deadline.
  late,

  /// No SLA: rejected or cancelled.
  none,
}

class Sla {
  const Sla(this.state, {this.used = 0, this.remaining = Duration.zero});

  final SlaState state;

  /// Share of the window used, 0..1.
  final double used;

  /// Time left (negative when overdue), or the margin / delay for met / late.
  final Duration remaining;
}

Sla slaOf(CaseSummary c, [DateTime? at]) {
  final now = at ?? DateTime.now();
  if (c.status == CaseStatus.rejected || c.status == CaseStatus.cancelled) return const Sla(SlaState.none);
  final due = c.dueAt == null ? null : DateTime.tryParse(c.dueAt!);
  if (due == null) return const Sla(SlaState.waiting);

  final start = DateTime.parse(c.slaStartedAt ?? c.submittedAt);
  final window = math.max(1, due.difference(start).inMilliseconds);

  if ((c.status == CaseStatus.completed || c.status == CaseStatus.closed) && c.completedAt != null) {
    final done = DateTime.parse(c.completedAt!);
    return Sla(
      done.isAfter(due) ? SlaState.late : SlaState.met,
      used: (done.difference(start).inMilliseconds / window).clamp(0, 1).toDouble(),
      remaining: due.difference(done),
    );
  }
  if (c.status.isFinal) return const Sla(SlaState.none);

  final used = (now.difference(start).inMilliseconds / window).clamp(0, 1).toDouble();
  return Sla(now.isAfter(due) ? SlaState.overdue : SlaState.running, used: used, remaining: due.difference(now));
}

bool isOverdue(CaseSummary c, [DateTime? now]) => slaOf(c, now).state == SlaState.overdue;
