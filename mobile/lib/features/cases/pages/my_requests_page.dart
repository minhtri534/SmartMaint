import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../app/theme.dart';
import '../../../shared/app_icons.dart';
import '../../../shared/blocks.dart';
import '../../../shared/buttons.dart';
import '../../../shared/page.dart';
import '../case_models.dart';
import '../cases_api.dart';
import '../widgets/case_list_view.dart';
import '../widgets/case_widgets.dart';

bool _isOpen(CaseSummary c) => !c.status.isFinal;

final _tabs = [
  CaseTab(label: 'Open', match: _isOpen, emptyText: 'You have no open requests.'),
  CaseTab(label: 'Finished', match: (c) => !_isOpen(c), emptyText: 'No finished requests yet.'),
  CaseTab(label: 'All', match: (_) => true, emptyText: 'You have not reported anything yet.'),
];

/// EMP-03 My requests (customer): "What is happening with what I reported?" Own and followed requests.
class MyRequestsPage extends ConsumerStatefulWidget {
  const MyRequestsPage({super.key, this.initialTab = 0});
  final int initialTab;

  @override
  ConsumerState<MyRequestsPage> createState() => _MyRequestsPageState();
}

class _MyRequestsPageState extends ConsumerState<MyRequestsPage> {
  late int _tab = widget.initialTab;

  @override
  Widget build(BuildContext context) {
    final data = ref.watch(casesProvider).value;
    final open = data?.where(_isOpen).toList() ?? const [];
    final inWork = open.where((c) => c.technician != null).length;
    // A+ 01/12: the floating tab bar leaves no room for a pinned button, so the main action opens the content.
    return LargeTitlePage(
      title: 'My requests',
      onRefresh: () => ref.refresh(casesProvider.future),
      actions: [
        IconButton(
          tooltip: 'Scan a QR label',
          onPressed: () => context.push('/scan'),
          icon: const AppIcon(AppIcons.scan),
        ),
      ],
      slivers: [
        if (data != null) SliverToBoxAdapter(child: PageSummary('${open.length} open, $inWork with a technician')),
        SliverToBoxAdapter(
          child: Padding(
            padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.l),
            child: PrimaryButton(
              label: 'New request',
              icon: AppIcons.add,
              onPressed: () => context.push('/requests/new'),
            ),
          ),
        ),
        CaseTabsSliver(
          tabs: _tabs,
          selected: _tab,
          onSelect: (i) => setState(() => _tab = i),
          rowNote: requestNote,
          showTechnician: true,
        ),
      ],
    );
  }
}
