import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/theme.dart';
import '../../../shared/app_icons.dart';
import '../../../shared/blocks.dart';
import '../../../shared/page.dart';
import '../../auth/auth_controller.dart';
import '../case_models.dart';
import '../cases_api.dart';
import '../sla.dart';
import '../widgets/case_list_view.dart';
import '../widgets/case_widgets.dart';

/// Meeting 07/11: a job given to me waits as "approved" until I accept it.
const _waiting = {CaseStatus.approved, CaseStatus.reopened};
const _inHand = {CaseStatus.accepted, CaseStatus.inProgress, CaseStatus.onHold};

/// Jobs to answer first, then overdue, then the nearest deadline.
int _byNextJob(CaseSummary a, CaseSummary b) {
  int flag(bool v) => v ? 1 : 0;
  final w = flag(_waiting.contains(b.status)) - flag(_waiting.contains(a.status));
  if (w != 0) return w;
  final o = flag(isOverdue(b)) - flag(isOverdue(a));
  if (o != 0) return o;
  return (a.dueAt ?? '9999').compareTo(b.dueAt ?? '9999');
}

/// TEC-02 Jobs (A+ 01/12): "What do I do next?" Only cases assigned to me. To do is split into "Needs your answer"
/// and "In hand"; a search field finds a job by code, room or asset. The QR scanner lives on the Today tab.
class WorkOrdersPage extends ConsumerStatefulWidget {
  const WorkOrdersPage({super.key, this.initialTab = 0});
  final int initialTab;

  @override
  ConsumerState<WorkOrdersPage> createState() => _WorkOrdersPageState();
}

class _WorkOrdersPageState extends ConsumerState<WorkOrdersPage> {
  late int _tab = widget.initialTab;
  final _search = TextEditingController();

  @override
  void dispose() {
    _search.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final me = ref.watch(currentUserProvider).id;
    bool mine(CaseSummary c) => c.technician?.id == me;
    final tabs = [
      CaseTab(
        label: 'To do',
        match: (c) => mine(c) && (_waiting.contains(c.status) || _inHand.contains(c.status)),
        sort: _byNextJob,
        emptyText: 'Nothing to do. New jobs from the staff appear here.',
      ),
      CaseTab(
        label: 'Done',
        match: (c) => mine(c) && c.status == CaseStatus.completed,
        emptyText: 'No finished work waiting for the staff to check.',
      ),
      CaseTab(
        label: 'Closed',
        match: (c) => mine(c) && c.status == CaseStatus.closed,
        emptyText: 'No closed jobs yet.',
      ),
    ];
    final data = ref.watch(casesProvider).value;
    final todo = data?.where(tabs[0].match).toList() ?? const <CaseSummary>[];
    final overdue = todo.where(isOverdue).length;
    final checking = data?.where(tabs[1].match).length ?? 0;
    final summary = [
      if (overdue > 0) '$overdue past the deadline',
      if (checking > 0) '$checking waiting for the staff to check',
    ];

    return LargeTitlePage(
      title: 'Jobs',
      onRefresh: () => ref.refresh(casesProvider.future),
      slivers: [
        if (data != null)
          SliverToBoxAdapter(
            child: PageSummary(summary.isEmpty ? 'Everything is on time.' : '${summary.join(', ')}.'),
          ),
        SliverToBoxAdapter(
          child: Padding(
            padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.m),
            child: TextField(
              controller: _search,
              textInputAction: TextInputAction.search,
              onChanged: (_) => setState(() {}),
              decoration: InputDecoration(
                hintText: 'Search code, asset or room',
                fillColor: c.surface,
                prefixIcon: Padding(padding: const EdgeInsets.all(13), child: AppIcon(AppIcons.search, size: 20, color: c.faint)),
                suffixIcon: _search.text.isEmpty
                    ? null
                    : IconButton(
                        tooltip: 'Clear',
                        onPressed: () => setState(_search.clear),
                        icon: AppIcon(AppIcons.close, size: 18, color: c.muted),
                      ),
              ),
            ),
          ),
        ),
        CaseTabsSliver(
          tabs: tabs,
          selected: _tab,
          onSelect: (i) => setState(() => _tab = i),
          rowNote: jobNote,
          query: _search.text,
          groupOf: _tab == 0 ? (c) => _waiting.contains(c.status) ? 'Needs your answer' : 'In hand' : null,
        ),
      ],
    );
  }
}
