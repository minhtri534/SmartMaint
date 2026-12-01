import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/theme.dart';
import '../../../shared/blocks.dart';
import '../case_models.dart';
import '../cases_api.dart';
import 'case_widgets.dart';

class CaseTab {
  const CaseTab({
    required this.label,
    required this.match,
    required this.emptyText,
    this.sort,
    this.note,
  });

  final String label;
  final bool Function(CaseSummary c) match;
  final String emptyText;
  final int Function(CaseSummary a, CaseSummary b)? sort;

  /// A finding above the rows of this tab, e.g. "2 waiting for your answer".
  final String? Function(List<CaseSummary> rows)? note;
}

/// The tabs (a segmented control, ≤ 5 options — web rule U4) and the rows of the chosen tab, as slivers.
class CaseTabsSliver extends ConsumerWidget {
  const CaseTabsSliver({
    super.key,
    required this.tabs,
    required this.selected,
    required this.onSelect,
    required this.rowNote,
    this.showTechnician = false,
    this.query = '',
    this.groupOf,
  });

  final List<CaseTab> tabs;
  final int selected;
  final ValueChanged<int> onSelect;
  final String Function(CaseSummary c) rowNote;
  final bool showTechnician;

  /// Typed in the search field: matches the code, title, fault, room, building or technician.
  final String query;

  /// A+ 01/12: splits the rows into labelled blocks (e.g. "Needs your answer" / "In hand"), in first-seen order.
  final String Function(CaseSummary c)? groupOf;

  static bool matches(CaseSummary c, String query) {
    final q = query.trim().toLowerCase();
    if (q.isEmpty) return true;
    return [
      c.code,
      c.title,
      c.serviceTypeName,
      c.location.roomName,
      c.location.buildingName,
      c.technician?.fullName ?? '',
    ].any((s) => s.toLowerCase().contains(q));
  }

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final cases = ref.watch(casesProvider);
    final data = cases.value;
    final tab = tabs[selected];
    final rows = data == null
        ? <CaseSummary>[]
        : (data.where((c) => tab.match(c) && matches(c, query)).toList()..sort(tab.sort ?? _newest));
    final note = data == null ? null : tab.note?.call(rows);
    final groups = <String, List<CaseSummary>>{};
    for (final c in rows) {
      (groups[groupOf?.call(c) ?? ''] ??= []).add(c);
    }

    return SliverList.list(
      children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.l),
          child: SizedBox(
            width: double.infinity,
            child: SegmentedButton<int>(
              showSelectedIcon: false,
              segments: [
                for (var i = 0; i < tabs.length; i++)
                  ButtonSegment(
                    value: i,
                    label: Text(
                      data == null ? tabs[i].label : '${tabs[i].label} ${data.where(tabs[i].match).length}',
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                    ),
                  ),
              ],
              selected: {selected},
              onSelectionChanged: (s) => onSelect(s.first),
            ),
          ),
        ),
        if (note != null) PageSummary(note),
        if (cases.isLoading && data == null)
          const LoadingBlock()
        else if (cases.hasError && data == null)
          ErrorBlock(message: '${cases.error}', onRetry: () => ref.invalidate(casesProvider))
        else if (rows.isEmpty)
          EmptyBlock(query.trim().isEmpty ? tab.emptyText : 'Nothing matches “${query.trim()}”.')
        else
          for (final g in groups.entries)
            Section(
              title: g.key.isEmpty ? null : '${g.key} · ${g.value.length}',
              children: [
                for (final c in g.value) CaseTile(c: c, note: rowNote(c), showTechnician: showTechnician),
              ],
            ),
      ],
    );
  }

  static int _newest(CaseSummary a, CaseSummary b) => b.submittedAt.compareTo(a.submittedAt);
}
