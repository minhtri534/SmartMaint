import '../../core/format.dart';
import '../cases/case_models.dart';

/*
 * Pure figures behind the two home screens (A+ 01/12), kept apart so they can be unit-tested.
 */

/// The customer's request to show big at the top: the one furthest along that is still open
/// (being fixed → assigned → fixed and being checked → just sent), the newest first on a tie. null = nothing open.
CaseSummary? pickNowCase(List<CaseSummary> cases) {
  int rank(CaseStatus s) => switch (s) {
        CaseStatus.inProgress || CaseStatus.onHold || CaseStatus.reopened => 0,
        CaseStatus.accepted || CaseStatus.approved => 1,
        CaseStatus.completed => 2,
        CaseStatus.pending => 3,
        _ => 9,
      };
  final open = cases.where((c) => rank(c.status) < 9).toList()
    ..sort((a, b) {
      final r = rank(a.status).compareTo(rank(b.status));
      return r != 0 ? r : b.submittedAt.compareTo(a.submittedAt);
    });
  return open.isEmpty ? null : open.first;
}

/// Average days from "sent" to "fixed" over the requests that were fixed (completed or closed). null = none fixed yet,
/// or no usable dates.
double? averageFixDays(List<CaseSummary> cases) {
  final spans = <Duration>[];
  for (final c in cases) {
    if (c.status != CaseStatus.completed && c.status != CaseStatus.closed) continue;
    final sent = Fmt.parse(c.submittedAt);
    final fixed = Fmt.parse(c.completedAt);
    if (sent == null || fixed == null || fixed.isBefore(sent)) continue;
    spans.add(fixed.difference(sent));
  }
  if (spans.isEmpty) return null;
  final minutes = spans.fold<int>(0, (n, d) => n + d.inMinutes) / spans.length;
  return minutes / (60 * 24);
}

/// The technician's next job to start: accepted, not started, the soonest planned start first (no plan = last).
CaseSummary? pickNextJob(List<CaseSummary> mine) {
  final ready = mine.where((c) => c.status == CaseStatus.accepted).toList()
    ..sort((a, b) => (a.plannedStartAt ?? '9999').compareTo(b.plannedStartAt ?? '9999'));
  return ready.isEmpty ? null : ready.first;
}

/// First and last word: "Hoang Van Nam" → "HN", "Mai Anh" → "MA"; one word → its first two letters.
String initialsOf(String fullName) {
  final words = fullName.trim().split(RegExp(r'\s+')).where((w) => w.isNotEmpty).toList();
  if (words.isEmpty) return '?';
  if (words.length == 1) return words.first.substring(0, words.first.length.clamp(1, 2)).toUpperCase();
  return (words.first[0] + words.last[0]).toUpperCase();
}
