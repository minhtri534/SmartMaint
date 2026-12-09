import 'package:animations/animations.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';

import '../../../app/theme.dart';
import '../../../core/api_error.dart';
import '../../../shared/app_icons.dart';
import '../../../shared/blocks.dart';
import '../../../shared/buttons.dart';
import '../../../shared/hero_band.dart';
import '../../../shared/page.dart';
import '../../../shared/photo_picker.dart';
import '../../../shared/picker_field.dart';
import '../case_models.dart';
import '../cases_api.dart';
import '../suggest.dart';

/// EMP-02 New request (F3 step ①), in 3 steps since A+ 01/12: ① the asset ② the problem ③ urgency and photos.
/// The customer names the asset by its code (typed or scanned) or finds it by place, in any building (meeting note
/// 18/11). The asset decides which fault categories are offered; the urgency starts at Normal and the staff correct
/// both on approval. [fromId] = "Submit again" after a rejection (a NEW case is made from the old content);
/// [roomId] / [assetId] = filled in from a QR label. Both start at step ② when the asset is known.
class NewRequestPage extends ConsumerStatefulWidget {
  const NewRequestPage({super.key, this.fromId, this.roomId, this.assetId});

  final int? fromId;
  final int? roomId;
  final int? assetId;

  @override
  ConsumerState<NewRequestPage> createState() => _NewRequestPageState();
}

class _NewRequestPageState extends ConsumerState<NewRequestPage> {
  static const _stepNames = ['Asset', 'The problem', 'Urgency, photos'];

  final _code = TextEditingController();
  final _title = TextEditingController();
  final _description = TextEditingController();
  final _descriptionFocus = FocusNode();

  int _step = 0;
  bool _back = false;

  int? _buildingId;
  int? _floorId;
  int? _roomId;
  int? _assetId;

  /// The asset found by its code, when it is not in the loaded room list yet.
  AssetLookup? _found;
  int? _serviceTypeId;
  Urgency _urgency = Urgency.normal;
  List<PickedPhoto> _photos = [];

  String? _codeError;
  bool _looking = false;
  bool _sending = false;
  bool _suggesting = false;
  RequestSuggestion? _suggestion;

  /// The description the last suggestion was made for (one AI call per text, not per keystroke).
  String _suggestedFor = '';
  String? _error;
  final Map<String, String> _errors = {};
  bool _prefilled = false;

  @override
  void initState() {
    super.initState();
    _descriptionFocus.addListener(() {
      if (!_descriptionFocus.hasFocus) _autoSuggest();
    });
  }

  @override
  void dispose() {
    _code.dispose();
    _title.dispose();
    _description.dispose();
    _descriptionFocus.dispose();
    super.dispose();
  }

  // ---------------------------------------------------------------------------
  // Pre-fill: "Submit again" or a QR label
  // ---------------------------------------------------------------------------

  void _prefill(List<Building> buildings) {
    if (_prefilled) return;
    if (widget.fromId != null) {
      final source = ref.read(caseDetailProvider(widget.fromId!)).value;
      if (source == null) return;
      _prefilled = true;
      _placeRoom(buildings, source.location.roomId);
      _assetId = source.asset?.id;
      _serviceTypeId = source.serviceTypeId;
      _urgency = source.urgency;
      _title.text = source.title;
      _description.text = source.description;
      _suggestedFor = source.description.trim();
    } else if (widget.roomId != null) {
      _prefilled = true;
      _placeRoom(buildings, widget.roomId!);
      _assetId = widget.assetId;
    } else {
      _prefilled = true;
    }
    if (_assetId != null && _roomId != null) _step = 1;
  }

  void _placeRoom(List<Building> buildings, int roomId) {
    for (final b in buildings) {
      for (final f in b.floors) {
        if (f.rooms.any((r) => r.id == roomId)) {
          _buildingId = b.id;
          _floorId = f.id;
          _roomId = roomId;
          return;
        }
      }
    }
  }

  // ---------------------------------------------------------------------------
  // Asset code (typed or scanned): the place comes with the asset
  // ---------------------------------------------------------------------------

  Future<void> _findByCode(List<Building> buildings, List<ServiceType> types) async {
    final id = parseAssetCode(_code.text);
    if (id == null) {
      setState(() => _codeError = 'Type the code as printed on the label, e.g. AS-000012.');
      return;
    }
    setState(() {
      _looking = true;
      _codeError = null;
      _found = null;
    });
    try {
      final asset = await ref.read(casesApiProvider).assetLookup(id);
      setState(() {
        if (asset.isRetired) {
          _codeError = 'This asset is no longer in service.';
          return;
        }
        _placeRoom(buildings, asset.location.roomId);
        if (_roomId != asset.location.roomId) {
          _codeError = 'No asset has this code.';
          return;
        }
        _assetId = asset.id;
        _found = asset;
        _keepFaultFor(types, asset.typeId);
        _errors.remove('asset');
      });
    } on ApiError catch (e) {
      setState(() => _codeError = e.status == 404 ? 'No asset has this code.' : e.message);
    } finally {
      if (mounted) setState(() => _looking = false);
    }
  }

  Future<void> _scan(List<Building> buildings, List<ServiceType> types) async {
    final id = await context.push<int>('/scan?pick=1');
    if (id == null || !mounted) return;
    _code.text = 'AS-${id.toString().padLeft(6, '0')}';
    await _findByCode(buildings, types);
  }

  /// Another asset may not have the chosen fault.
  void _keepFaultFor(List<ServiceType> types, int? typeId) {
    final fault = types.where((s) => s.id == _serviceTypeId).firstOrNull;
    if (fault?.assetTypeId != null && fault!.assetTypeId != typeId) _serviceTypeId = null;
  }

  // ---------------------------------------------------------------------------
  // AI suggestion (team rules: AI only suggests). Asked once when the customer leaves the description; the suggested
  // fault is marked with a spark, the customer taps it to choose it. The suggested urgency is shown on step ③.
  // ---------------------------------------------------------------------------

  Future<void> _autoSuggest() async {
    final text = _description.text.trim();
    if (text.length < 15 || text == _suggestedFor || _suggesting) return;
    final types = ref.read(serviceTypesProvider).value;
    if (types == null) return;
    _suggestedFor = text;
    setState(() => _suggesting = true);
    RequestSuggestion result;
    try {
      result = await ref.read(casesApiProvider).requestSuggestion(text);
      if (!result.available) result = suggestByRules(text, types);
    } on ApiError {
      result = suggestByRules(text, types);
    }
    if (!mounted) return;
    setState(() {
      _suggesting = false;
      _suggestion = result;
    });
  }

  // ---------------------------------------------------------------------------
  // Steps and send
  // ---------------------------------------------------------------------------

  /// The errors of one step (the whole form is checked again on send).
  Map<String, String> _check(int step) {
    final e = <String, String>{};
    if (step == 0) {
      if (_buildingId == null) e['building'] = 'Choose a building.';
      if (_floorId == null) e['floor'] = 'Choose a floor.';
      if (_roomId == null) e['room'] = 'Choose a room.';
      if (_assetId == null) e['asset'] = 'Choose the asset that has the problem.';
    } else if (step == 1) {
      final title = _title.text.trim();
      final description = _description.text.trim();
      if (title.length < 5) e['title'] = 'At least 5 characters.';
      if (title.length > 120) e['title'] = 'At most 120 characters.';
      if (description.length < 15) e['description'] = 'Describe the problem in at least 15 characters.';
      if (description.length > 2000) e['description'] = 'At most 2000 characters.';
      if (_serviceTypeId == null) e['serviceType'] = 'Choose the fault category.';
    }
    return e;
  }

  static int _stepOf(String field) => switch (field) {
        'building' || 'floor' || 'room' || 'asset' => 0,
        'title' || 'description' || 'serviceType' => 1,
        _ => 2,
      };

  void _go(int step) {
    FocusScope.of(context).unfocus();
    setState(() {
      _back = step < _step;
      _step = step;
    });
  }

  void _continue() {
    final e = _check(_step);
    setState(() {
      _errors
        ..removeWhere((k, _) => _stepOf(k) == _step)
        ..addAll(e);
    });
    if (e.isNotEmpty) {
      HapticFeedback.heavyImpact();
      return;
    }
    if (_step == 1) _autoSuggest();
    _go(_step + 1);
  }

  Future<void> _submit() async {
    final all = {..._check(0), ..._check(1)};
    setState(() {
      _error = null;
      _errors
        ..clear()
        ..addAll(all);
    });
    if (all.isNotEmpty) {
      HapticFeedback.heavyImpact();
      _go(all.keys.map(_stepOf).reduce((a, b) => a < b ? a : b));
      return;
    }
    setState(() => _sending = true);
    try {
      final created = await ref.read(casesApiProvider).create(
            title: _title.text.trim(),
            description: _description.text.trim(),
            serviceTypeId: _serviceTypeId!,
            roomId: _roomId!,
            assetId: _assetId,
            photos: _photos.map((p) => p.dataUrl).toList(),
            urgency: _urgency,
          );
      ref.invalidate(casesProvider);
      HapticFeedback.mediumImpact();
      if (!mounted) return;
      showToast(context, 'Request ${created.code} sent.');
      context.pushReplacement('/cases/${created.id}');
    } on ApiError catch (e) {
      setState(() {
        _sending = false;
        _error = e.message;
        for (final f in ['title', 'description', 'serviceTypeId', 'roomId', 'assetId', 'photos']) {
          final m = e.field(f);
          if (m != null) _errors[f.replaceAll('Id', '')] = m;
        }
      });
      final first = _errors.keys.map(_stepOf).fold<int>(2, (a, b) => a < b ? a : b);
      if (first != _step) _go(first);
    }
  }

  @override
  Widget build(BuildContext context) {
    final types = ref.watch(serviceTypesProvider);
    final buildings = ref.watch(buildingsProvider);
    if (widget.fromId != null) ref.watch(caseDetailProvider(widget.fromId!));
    final resubmit = widget.fromId != null;

    final ready = types.value != null && buildings.value != null;
    if (ready) _prefill(buildings.value!);
    final last = _step == _stepNames.length - 1;

    return PopScope(
      canPop: _step == 0,
      onPopInvokedWithResult: (didPop, _) {
        if (!didPop) _go(_step - 1);
      },
      child: Scaffold(
        appBar: AppBar(
          title: Text(resubmit ? 'Submit again' : 'New request'),
          leading: IconButton(
            tooltip: _step == 0 ? 'Close' : 'Back',
            icon: AppIcon(_step == 0 ? AppIcons.close : AppIcons.back),
            onPressed: () => _step == 0 ? Navigator.of(context).maybePop() : _go(_step - 1),
          ),
          bottom: PreferredSize(preferredSize: const Size.fromHeight(46), child: _Stepper(names: _stepNames, step: _step)),
          // Direction 3 (01/12): the navy band with the grid, rounded at the bottom like every other screen.
          flexibleSpace: const ClipRRect(borderRadius: BorderRadius.vertical(bottom: HeroBand.radius), child: HeroBackdrop()),
          shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(bottom: HeroBand.radius)),
        ),
        body: switch ((types, buildings)) {
          (AsyncValue(:final error?), _) || (_, AsyncValue(:final error?)) => ListView(
              children: [
                ErrorBlock(
                  message: '$error',
                  onRetry: () {
                    ref.invalidate(serviceTypesProvider);
                    ref.invalidate(buildingsProvider);
                  },
                ),
              ],
            ),
          _ when !ready => ListView(children: const [LoadingBlock(rows: 4)]),
          _ => PageTransitionSwitcher(
              reverse: _back,
              duration: Motion.off(context) ? Duration.zero : Motion.slow,
              transitionBuilder: (child, a, b) => SharedAxisTransition(
                animation: a,
                secondaryAnimation: b,
                transitionType: SharedAxisTransitionType.horizontal,
                fillColor: Colors.transparent,
                child: child,
              ),
              child: KeyedSubtree(
                key: ValueKey(_step),
                child: _page(context, types.value!, buildings.value!),
              ),
            ),
        },
        bottomNavigationBar: ready
            ? BottomBar(
                child: last
                    ? PrimaryButton(
                        label: resubmit ? 'Send again' : 'Send request',
                        icon: AppIcons.send,
                        loading: _sending,
                        onPressed: _submit,
                      )
                    : PrimaryButton(label: 'Continue', onPressed: _continue),
              )
            : null,
      ),
    );
  }

  Widget _page(BuildContext context, List<ServiceType> types, List<Building> buildings) {
    final assets = _roomId == null ? null : ref.watch(assetsProvider(_roomId!));
    final assetList = assets?.value ?? const <AssetRef>[];
    final asset = assetList.where((a) => a.id == _assetId).firstOrNull;
    final assetTypeId = asset?.typeId ?? (_found != null && _found!.id == _assetId ? _found!.typeId : null);
    final faults = assetTypeId == null
        ? <ServiceType>[]
        : (types.where((s) => s.assetTypeId == null || s.assetTypeId == assetTypeId).toList()
          // Faults of this kind of asset first, then the ones every asset can have.
          ..sort((a, b) => (a.assetTypeId == null ? 1 : 0).compareTo(b.assetTypeId == null ? 1 : 0)));
    final source = widget.fromId == null ? null : ref.read(caseDetailProvider(widget.fromId!)).value;

    final children = switch (_step) {
      0 => _assetStep(context, types, buildings, assets, assetList),
      1 => _problemStep(context, faults, asset, buildings),
      _ => _urgencyStep(context),
    };
    return ListView(
      padding: const EdgeInsets.only(top: Space.l, bottom: Space.xxl),
      keyboardDismissBehavior: ScrollViewKeyboardDismissBehavior.onDrag,
      children: [
        if (_step == 0)
          PageSummary(
            source != null
                ? 'Filled in from ${source.code}. Add what was missing and send it again.'
                : "Your building's facility staff reviews it during office hours.",
          ),
        if (_error != null) InfoBanner(_error!, tone: BannerTone.danger),
        ...children,
      ],
    );
  }

  // ① Which asset ----------------------------------------------------------------

  List<Widget> _assetStep(
    BuildContext context,
    List<ServiceType> types,
    List<Building> buildings,
    AsyncValue<List<AssetRef>>? assets,
    List<AssetRef> assetList,
  ) {
    final colors = context.colors;
    final building = buildings.where((b) => b.id == _buildingId).firstOrNull;
    final floor = building?.floors.where((f) => f.id == _floorId).firstOrNull;

    void clearFrom(String level) {
      if (level == 'building') _floorId = null;
      if (level != 'room') _roomId = null;
      _assetId = null;
      _serviceTypeId = null;
      _found = null;
    }

    return [
      Section(
        title: 'By the code on its label',
        padded: true,
        footer: 'The code is printed under the QR label on the asset. No code? Find it by place below.',
        children: [
          Row(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Expanded(
                child: TextField(
                  controller: _code,
                  textCapitalization: TextCapitalization.characters,
                  autocorrect: false,
                  textInputAction: TextInputAction.search,
                  onSubmitted: (_) => _findByCode(buildings, types),
                  onChanged: (_) => _codeError == null ? null : setState(() => _codeError = null),
                  decoration: InputDecoration(labelText: 'Asset code', hintText: 'AS-000012', errorText: _codeError),
                ),
              ),
              const SizedBox(width: Space.s),
              SizedBox(
                height: 54,
                child: OutlinedButton(
                  onPressed: _looking ? null : () => _findByCode(buildings, types),
                  child: _looking
                      ? const SizedBox.square(dimension: 18, child: CircularProgressIndicator(strokeWidth: 2))
                      : const Text('Find'),
                ),
              ),
              const SizedBox(width: Space.s),
              SizedBox(
                height: 54,
                width: 54,
                child: OutlinedButton(
                  style: OutlinedButton.styleFrom(padding: EdgeInsets.zero, minimumSize: const Size(54, 54)),
                  onPressed: () => _scan(buildings, types),
                  child: const AppIcon(AppIcons.scan, semanticLabel: 'Scan the QR label'),
                ),
              ),
            ],
          ),
          if (_found != null)
            Padding(
              padding: const EdgeInsets.only(top: Space.s),
              child: Text(
                '${_found!.name} · ${_found!.location.roomName}, ${_found!.location.floorName}. The place below is filled in.',
                style: context.text.bodySmall?.copyWith(color: colors.positive),
              ),
            ),
        ],
      ),
      Section(
        title: 'Or by place',
        padded: true,
        children: [
          PickerField<int>(
            label: 'Building',
            value: _buildingId,
            error: _errors['building'],
            options: [for (final b in buildings) PickerOption(b.id, b.name)],
            onChanged: (v) => setState(() {
              _buildingId = v;
              clearFrom('building');
            }),
          ),
          fieldGap,
          PickerField<int>(
            label: 'Floor',
            value: _floorId,
            enabled: building != null,
            error: _errors['floor'],
            options: [for (final f in building?.floors ?? const <Floor>[]) PickerOption(f.id, f.name)],
            onChanged: (v) => setState(() {
              _floorId = v;
              clearFrom('floor');
            }),
          ),
          fieldGap,
          PickerField<int>(
            label: 'Room',
            value: _roomId,
            enabled: floor != null,
            error: _errors['room'],
            options: [for (final r in floor?.rooms ?? const <Room>[]) PickerOption(r.id, r.name)],
            onChanged: (v) => setState(() {
              _roomId = v;
              clearFrom('room');
            }),
          ),
          fieldGap,
          PickerField<int>(
            label: 'Asset',
            value: _assetId,
            enabled: _roomId != null,
            error: _errors['asset'] ?? (assets?.hasError == true ? '${assets!.error}' : null),
            hint: assets?.isLoading == true ? 'Loading the assets of this room…' : null,
            emptyText: 'This room has no assets to report on.',
            options: [
              for (final a in assetList) PickerOption(a.id, a.name, sub: a.code),
              if (_found != null && !assetList.any((a) => a.id == _found!.id))
                PickerOption(_found!.id, _found!.name, sub: _found!.code),
            ],
            onChanged: (v) => setState(() {
              _assetId = v;
              _errors.remove('asset');
              _keepFaultFor(types, assetList.where((a) => a.id == v).firstOrNull?.typeId);
            }),
          ),
        ],
      ),
    ];
  }

  // ② The problem ----------------------------------------------------------------

  List<Widget> _problemStep(BuildContext context, List<ServiceType> faults, AssetRef? asset, List<Building> buildings) {
    final colors = context.colors;
    final name = asset?.name ?? (_found?.id == _assetId ? _found?.name : null) ?? 'Asset';
    final code = asset?.code ?? (_found?.id == _assetId ? _found?.code : null);
    String? place;
    for (final b in buildings) {
      for (final f in b.floors) {
        for (final r in f.rooms) {
          if (r.id == _roomId) place = '${b.name} · ${r.name}';
        }
      }
    }
    final suggested = _suggestion?.serviceTypeId;
    final fromQr = widget.roomId != null && widget.assetId == _assetId;

    return [
      Padding(
        padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.xl),
        child: AppCard(
          onTap: () => _go(0),
          padding: const EdgeInsets.symmetric(horizontal: Space.l - 2, vertical: Space.m),
          child: Row(
            children: [
              Container(
                width: 38,
                height: 38,
                decoration: BoxDecoration(color: colors.accentSoft, borderRadius: BorderRadius.circular(12)),
                alignment: Alignment.center,
                child: AppIcon(AppIcons.building, size: 21, color: colors.accent),
              ),
              const SizedBox(width: Space.m),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(code == null ? name : '$name · $code', maxLines: 1, overflow: TextOverflow.ellipsis, style: context.text.titleSmall),
                    if (place != null) Text(place, maxLines: 1, overflow: TextOverflow.ellipsis, style: context.text.bodySmall),
                  ],
                ),
              ),
              if (fromQr) const Pill('From QR'),
            ],
          ),
        ),
      ),
      Section(
        title: 'Describe the problem',
        padded: true,
        children: [
          TextField(
            controller: _title,
            maxLength: 120,
            textCapitalization: TextCapitalization.sentences,
            decoration: InputDecoration(labelText: 'Title', hintText: 'e.g. Air conditioner not cooling', errorText: _errors['title']),
          ),
          const SizedBox(height: Space.s),
          TextField(
            controller: _description,
            focusNode: _descriptionFocus,
            minLines: 4,
            maxLines: 10,
            maxLength: 2000,
            textCapitalization: TextCapitalization.sentences,
            decoration: InputDecoration(
              labelText: 'What happens',
              hintText: 'What happens, since when, and exactly where (which desk, unit or stall).',
              alignLabelWithHint: true,
              errorText: _errors['description'],
            ),
          ),
        ],
      ),
      Section(
        title: 'Fault category',
        padded: true,
        footer: _suggesting
            ? 'The assistant is reading your description…'
            : suggested != null && faults.any((f) => f.id == suggested)
                ? (_suggestion!.available
                    ? 'The assistant suggests the one with a spark. Tap a category to choose it.'
                    : 'The AI is offline; the one with a spark matched your words. Tap a category to choose it.')
                // Leader 09/12: "Other" is for a fault not in the list; the staff may change it on approval.
                : faults.any((f) => f.id == _serviceTypeId && f.groupName == 'Other')
                    ? 'You chose Other: describe the problem fully under "What happens". The staff sets the category.'
                    : 'The categories depend on the asset.',
        children: [
          if (faults.isEmpty)
            Text('Choose the asset first: the categories depend on it.', style: context.text.bodySmall)
          else
            Wrap(
              spacing: Space.s,
              runSpacing: Space.s,
              children: [
                for (final f in faults)
                  _FaultChip(
                    label: f.name,
                    selected: f.id == _serviceTypeId,
                    suggested: f.id == suggested,
                    onTap: () => setState(() {
                      HapticFeedback.selectionClick();
                      _serviceTypeId = f.id;
                      _errors.remove('serviceType');
                    }),
                  ),
              ],
            ),
          if (_errors['serviceType'] != null)
            Padding(
              padding: const EdgeInsets.only(top: Space.s),
              child: Text(_errors['serviceType']!, style: context.text.bodySmall?.copyWith(color: colors.negative)),
            ),
          for (final tip in _suggestion?.tips ?? const <String>[])
            Padding(
              padding: const EdgeInsets.only(top: Space.s),
              child: Text('• $tip', style: context.text.bodySmall?.copyWith(color: colors.ink)),
            ),
        ],
      ),
    ];
  }

  // ③ Urgency and photos -----------------------------------------------------------

  List<Widget> _urgencyStep(BuildContext context) {
    final colors = context.colors;
    final suggested = _suggestion?.available == true ? _suggestion?.urgency : null;
    return [
      Section(
        title: 'How urgent',
        footer: 'Emergency stays Pending until the staff confirm it. If anyone is in danger, call 114 / 115 first.',
        children: [
          RadioGroup<Urgency>(
            groupValue: _urgency,
            onChanged: (v) => setState(() => _urgency = v ?? _urgency),
            child: Column(
              children: [
                for (final u in Urgency.values)
                  RadioListTile<Urgency>(
                    value: u,
                    title: Row(
                      children: [
                        Text(u.label, style: context.text.titleSmall),
                        if (u == suggested) ...[
                          const SizedBox(width: Space.s),
                          AppIcon(AppIcons.spark, size: 15, color: colors.accent),
                          const SizedBox(width: 3),
                          Text('suggested', style: context.text.labelSmall?.copyWith(color: colors.accent)),
                        ],
                      ],
                    ),
                    subtitle: Text(u.hint, style: context.text.bodySmall),
                  ),
              ],
            ),
          ),
        ],
      ),
      Section(
        title: 'Photos',
        padded: true,
        children: [
          PhotoField(
            label: 'Up to 5 photos of the problem',
            photos: _photos,
            onChanged: (p) => setState(() => _photos = p),
          ),
        ],
      ),
    ];
  }
}

/// The three steps under the title: a bar per step, its name below (done ✓, current in bold).
class _Stepper extends StatelessWidget {
  const _Stepper({required this.names, required this.step});
  final List<String> names;
  final int step;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return Semantics(
      label: 'Step ${step + 1} of ${names.length}: ${names[step]}',
      excludeSemantics: true,
      child: Padding(
        padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, 18),
        child: Row(
          children: [
            for (var i = 0; i < names.length; i++) ...[
              if (i > 0) const SizedBox(width: 6),
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    AnimatedContainer(
                      duration: Motion.off(context) ? Duration.zero : Motion.medium,
                      height: 4,
                      decoration: BoxDecoration(
                        color: i <= step ? c.badge : c.heroInk.withValues(alpha: 0.2),
                        borderRadius: BorderRadius.circular(2),
                      ),
                    ),
                    const SizedBox(height: 5),
                    Text(
                      i < step ? '${names[i]} ✓' : names[i],
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: context.text.labelSmall?.copyWith(
                        fontSize: 11.5,
                        color: i < step ? c.badge : (i == step ? c.heroInk : c.heroMuted),
                        fontWeight: i == step ? FontWeight.w700 : FontWeight.w500,
                      ),
                    ),
                  ],
                ),
              ),
            ],
          ],
        ),
      ),
    );
  }
}

/// One fault category to choose; the assistant's suggestion carries a spark until the customer picks.
class _FaultChip extends StatelessWidget {
  const _FaultChip({required this.label, required this.selected, required this.suggested, required this.onTap});
  final String label;
  final bool selected;
  final bool suggested;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return Semantics(
      button: true,
      selected: selected,
      label: suggested ? '$label, suggested' : label,
      excludeSemantics: true,
      child: Material(
        color: selected ? c.accentSoft : c.surface,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(Radii.control),
          side: BorderSide(color: selected ? c.accent : (suggested ? c.accent.withValues(alpha: 0.5) : c.border), width: selected ? 1.5 : 1),
        ),
        child: InkWell(
          borderRadius: BorderRadius.circular(Radii.control),
          onTap: onTap,
          child: ConstrainedBox(
            constraints: const BoxConstraints(minHeight: 40),
            child: Padding(
              padding: const EdgeInsets.symmetric(horizontal: Space.m, vertical: Space.s),
              child: Row(
                mainAxisSize: MainAxisSize.min,
                children: [
                  if (suggested) ...[AppIcon(AppIcons.spark, size: 15, color: c.accent), const SizedBox(width: 5)],
                  Flexible(
                    child: Text(
                      label,
                      style: context.text.bodyMedium?.copyWith(
                        color: selected ? c.accentInk : c.ink,
                        fontWeight: selected ? FontWeight.w600 : null,
                      ),
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
