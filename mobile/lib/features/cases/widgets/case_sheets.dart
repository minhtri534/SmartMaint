import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../../app/theme.dart';
import '../../../core/api_error.dart';
import '../../../core/format.dart';
import '../../../shared/app_icons.dart';
import '../../../shared/page.dart';
import '../../../shared/photo_picker.dart';
import '../case_models.dart';
import '../cases_api.dart';

/*
 * The sheets behind the case actions (the web's dialogs). Each sheet validates like the web's zod schema, sends one
 * request, refreshes the case and closes; server errors show inside the sheet.
 */

/// Base for a sheet that sends one request.
abstract class _SendState<T extends ConsumerStatefulWidget> extends ConsumerState<T> {
  bool busy = false;
  String? error;

  Future<void> send(int caseId, Future<CaseDetail> Function(CasesApi api) call, {String? done}) async {
    setState(() {
      busy = true;
      error = null;
    });
    try {
      await runCaseAction(ref, caseId, call);
      HapticFeedback.mediumImpact();
      if (!mounted) return;
      final messenger = ScaffoldMessenger.of(context);
      Navigator.of(context).pop(true);
      if (done != null) messenger.showSnackBar(SnackBar(content: Text(done)));
    } on ApiError catch (e) {
      setState(() {
        busy = false;
        error = e.message;
      });
    }
  }
}

// ---------------------------------------------------------------------------
// A reason (cancel, decline, still not fixed)
// ---------------------------------------------------------------------------

Future<void> showReasonSheet(
  BuildContext context, {
  required int caseId,
  required String title,
  required String description,
  required String label,
  required String placeholder,
  required String confirm,
  required String done,
  required Future<CaseDetail> Function(CasesApi api, String reason) action,
}) =>
    showAppSheet(
      context,
      title: title,
      description: description,
      builder: (_) => _ReasonForm(
        caseId: caseId,
        label: label,
        placeholder: placeholder,
        confirm: confirm,
        done: done,
        action: action,
      ),
    );

class _ReasonForm extends ConsumerStatefulWidget {
  const _ReasonForm({
    required this.caseId,
    required this.label,
    required this.placeholder,
    required this.confirm,
    required this.done,
    required this.action,
  });

  final int caseId;
  final String label;
  final String placeholder;
  final String confirm;
  final String done;
  final Future<CaseDetail> Function(CasesApi api, String reason) action;

  @override
  ConsumerState<_ReasonForm> createState() => _ReasonFormState();
}

class _ReasonFormState extends _SendState<_ReasonForm> {
  final _text = TextEditingController();
  String? _fieldError;

  @override
  void dispose() {
    _text.dispose();
    super.dispose();
  }

  void _submit() {
    final v = _text.text.trim();
    if (v.length < 10) {
      setState(() => _fieldError = 'At least 10 characters.');
      return;
    }
    if (v.length > 500) {
      setState(() => _fieldError = 'At most 500 characters.');
      return;
    }
    send(widget.caseId, (api) => widget.action(api, v), done: widget.done);
  }

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        TextField(
          controller: _text,
          autofocus: true,
          minLines: 3,
          maxLines: 6,
          maxLength: 500,
          textCapitalization: TextCapitalization.sentences,
          decoration: InputDecoration(labelText: widget.label, hintText: widget.placeholder, errorText: _fieldError),
          onChanged: (_) => _fieldError == null ? null : setState(() => _fieldError = null),
        ),
        SheetActions(label: widget.confirm, onPressed: _submit, loading: busy, error: error),
      ],
    );
  }
}

// ---------------------------------------------------------------------------
// DLG-14 Rate the service
// ---------------------------------------------------------------------------

Future<void> showRateSheet(BuildContext context, int caseId) => showAppSheet(
      context,
      title: 'Rate the service',
      description: 'Optional. You can rate each case once.',
      builder: (_) => _RateForm(caseId: caseId),
    );

class _RateForm extends ConsumerStatefulWidget {
  const _RateForm({required this.caseId});
  final int caseId;

  @override
  ConsumerState<_RateForm> createState() => _RateFormState();
}

class _RateFormState extends _SendState<_RateForm> {
  int _stars = 0;
  final _comment = TextEditingController();
  String? _starsError;

  @override
  void dispose() {
    _comment.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Semantics(
          label: 'Rating, $_stars of 5 stars',
          child: Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              for (var i = 1; i <= 5; i++)
                IconButton(
                  iconSize: 40,
                  tooltip: '$i star${i == 1 ? '' : 's'}',
                  onPressed: () {
                    HapticFeedback.selectionClick();
                    setState(() {
                      _stars = i;
                      _starsError = null;
                    });
                  },
                  // Filled star stays Material: the free Hugeicons set has no filled style.
                  icon: i <= _stars ? Icon(Icons.star_rounded, color: c.accent) : AppIcon(AppIcons.star, size: 36, color: c.faint),
                ),
            ],
          ),
        ),
        if (_starsError != null)
          Text(_starsError!, textAlign: TextAlign.center, style: context.text.bodySmall?.copyWith(color: c.negative)),
        fieldGap,
        TextField(
          controller: _comment,
          minLines: 2,
          maxLines: 5,
          maxLength: 500,
          textCapitalization: TextCapitalization.sentences,
          decoration: const InputDecoration(labelText: 'Comment', hintText: 'Optional'),
        ),
        SheetActions(
          label: 'Send rating',
          loading: busy,
          error: error,
          onPressed: () {
            if (_stars == 0) {
              setState(() => _starsError = 'Choose 1 to 5 stars.');
              return;
            }
            send(widget.caseId, (api) => api.rate(widget.caseId, _stars, _comment.text.trim()), done: 'Thank you for your rating.');
          },
        ),
      ],
    );
  }
}

// ---------------------------------------------------------------------------
// Completed: nothing to fill in, the sheet shows what was recorded so a missing piece can be added first
// ---------------------------------------------------------------------------

Future<void> showCompleteSheet(BuildContext context, CaseDetail c) => showAppSheet(
      context,
      title: 'Mark as completed',
      description: 'The staff check the work and close the case. Check what was recorded first.',
      builder: (_) => _CompleteForm(c: c),
    );

class _CompleteForm extends ConsumerStatefulWidget {
  const _CompleteForm({required this.c});
  final CaseDetail c;

  @override
  ConsumerState<_CompleteForm> createState() => _CompleteFormState();
}

class _CompleteFormState extends _SendState<_CompleteForm> {
  @override
  Widget build(BuildContext context) {
    final c = widget.c;
    final colors = context.colors;
    final pendingTasks = c.tasks.where((t) => t.status == TaskStatus.pending).length;
    Widget line(String label, String value, {bool warn = false}) => Padding(
          padding: const EdgeInsets.symmetric(vertical: 6),
          child: Row(
            children: [
              Expanded(child: Text(label, style: context.text.bodyMedium?.copyWith(color: colors.muted))),
              Text(
                value,
                style: context.text.bodyMedium?.copyWith(
                  color: warn ? colors.negative : colors.ink,
                  fontWeight: FontWeight.w600,
                  fontFeatures: const [FontFeature.tabularFigures()],
                ),
              ),
            ],
          ),
        );
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        if (c.tasks.isNotEmpty) line(c.isPreventive ? 'Checklist' : 'Tasks', c.taskProgress, warn: pendingTasks > 0),
        line('Work hours', '${c.workedHoursAt(DateTime.now()).toStringAsFixed(2)} h'),
        line('Costs', c.costs == null || c.costs!.isEmpty ? 'None' : Fmt.vnd(c.totalCost ?? 0)),
        if (pendingTasks > 0)
          Padding(
            padding: const EdgeInsets.only(top: Space.s),
            child: Text(
              '$pendingTasks ${pendingTasks == 1 ? 'task is' : 'tasks are'} not done yet.',
              style: context.text.bodySmall?.copyWith(color: colors.negative),
            ),
          ),
        const SizedBox(height: Space.s),
        SheetActions(
          label: 'Mark completed',
          loading: busy,
          error: error,
          onPressed: () => send(c.id, (api) => api.complete(c.id), done: 'Sent to the staff to check.'),
        ),
      ],
    );
  }
}

// ---------------------------------------------------------------------------
// Work hours
// ---------------------------------------------------------------------------

Future<void> showHoursSheet(BuildContext context, CaseDetail c) => showAppSheet(
      context,
      title: 'Work hours',
      description: 'The clock runs while the case is In progress. Type the total if it is wrong.',
      builder: (_) => _HoursForm(c: c),
    );

class _HoursForm extends ConsumerStatefulWidget {
  const _HoursForm({required this.c});
  final CaseDetail c;

  @override
  ConsumerState<_HoursForm> createState() => _HoursFormState();
}

class _HoursFormState extends _SendState<_HoursForm> {
  late final _hours = TextEditingController(
    text: widget.c.workedHoursAt(DateTime.now()) > 0 ? widget.c.workedHoursAt(DateTime.now()).toStringAsFixed(2) : '',
  );
  String? _fieldError;

  @override
  void dispose() {
    _hours.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    final c = widget.c;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text(
          c.clockStartedAt != null ? 'The clock is running.' : 'The clock is stopped.',
          style: context.text.bodySmall,
        ),
        fieldGap,
        TextField(
          controller: _hours,
          keyboardType: const TextInputType.numberWithOptions(decimal: true),
          inputFormatters: [FilteringTextInputFormatter.allow(RegExp(r'[0-9.,]'))],
          decoration: InputDecoration(
            labelText: 'Total hours',
            helperText: 'e.g. 1.5 for an hour and a half.',
            suffixText: 'h',
            errorText: _fieldError,
          ),
        ),
        SheetActions(
          label: 'Save hours',
          loading: busy,
          error: error,
          onPressed: () {
            final h = double.tryParse(_hours.text.replaceAll(',', '.'));
            // Same limits as the API (LogHoursRequestValidator, BM02 SR-18).
            if (h == null || h <= 0 || h > 200) {
              setState(() => _fieldError = 'More than 0 and at most 200 hours.');
              return;
            }
            send(c.id, (api) => api.logHours(c.id, h), done: 'Work hours saved.');
          },
        ),
      ],
    );
  }
}

// ---------------------------------------------------------------------------
// Add / edit a cost the technician paid, with the receipt
// ---------------------------------------------------------------------------

Future<void> showCostSheet(BuildContext context, int caseId, {Cost? cost}) => showAppSheet(
      context,
      title: cost == null ? 'Add a cost' : 'Edit cost',
      description: 'Something you paid for this case, with the receipt.',
      builder: (_) => _CostForm(caseId: caseId, cost: cost),
    );

class _CostForm extends ConsumerStatefulWidget {
  const _CostForm({required this.caseId, this.cost});
  final int caseId;
  final Cost? cost;

  @override
  ConsumerState<_CostForm> createState() => _CostFormState();
}

class _CostFormState extends _SendState<_CostForm> {
  late final _name = TextEditingController(text: widget.cost?.name);
  late final _description = TextEditingController(text: widget.cost?.description);
  late final _amount = TextEditingController(
    text: widget.cost == null ? '' : Fmt.groupDigits('${widget.cost!.amount}'),
  );
  late final _receipt = TextEditingController(text: widget.cost?.receiptCode);
  List<PickedPhoto> _photo = [];
  final Map<String, String> _errors = {};

  @override
  void dispose() {
    for (final c in [_name, _description, _amount, _receipt]) {
      c.dispose();
    }
    super.dispose();
  }

  void _submit() {
    _errors.clear();
    final name = _name.text.trim();
    if (name.length < 2) _errors['name'] = 'At least 2 characters.';
    if (name.length > 150) _errors['name'] = 'At most 150 characters.';
    if (_description.text.trim().length > 300) _errors['description'] = 'At most 300 characters.';
    if (!Fmt.isAmount(_amount.text)) _errors['amount'] = 'A whole number of VND, e.g. 150 000.';
    if (_receipt.text.trim().isEmpty && _photo.isEmpty && widget.cost?.receiptUrl == null) {
      _errors['receiptCode'] = 'Add the receipt number or a photo of the receipt.';
    }
    setState(() {});
    if (_errors.isNotEmpty) return;
    send(
      widget.caseId,
      (api) => api.saveCost(
        widget.caseId,
        costId: widget.cost?.id,
        name: name,
        description: _description.text.trim().isEmpty ? null : _description.text.trim(),
        amount: Fmt.amountOf(_amount.text),
        receiptCode: _receipt.text.trim().isEmpty ? null : _receipt.text.trim(),
        receiptPhoto: _photo.isEmpty ? null : _photo.first.dataUrl,
      ),
      done: widget.cost == null ? 'Cost added.' : 'Cost saved.',
    );
  }

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        TextField(
          controller: _name,
          textCapitalization: TextCapitalization.sentences,
          decoration: InputDecoration(labelText: 'Title', hintText: 'e.g. Capacitor 35uF', errorText: _errors['name']),
        ),
        fieldGap,
        TextField(
          controller: _description,
          textCapitalization: TextCapitalization.sentences,
          decoration: InputDecoration(
            labelText: 'Description',
            hintText: 'Optional, e.g. bought at the shop on Le Loi',
            errorText: _errors['description'],
          ),
        ),
        fieldGap,
        TextField(
          controller: _amount,
          keyboardType: TextInputType.number,
          inputFormatters: [
            TextInputFormatter.withFunction((old, next) {
              final text = Fmt.groupDigits(next.text);
              return TextEditingValue(text: text, selection: TextSelection.collapsed(offset: text.length));
            }),
          ],
          decoration: InputDecoration(labelText: 'Amount', suffixText: 'VND', errorText: _errors['amount']),
        ),
        fieldGap,
        TextField(
          controller: _receipt,
          decoration: InputDecoration(
            labelText: 'Receipt number',
            hintText: 'e.g. R-102',
            helperText: 'The number, a photo of the receipt, or both.',
            errorText: _errors['receiptCode'],
          ),
        ),
        fieldGap,
        PhotoField(
          label: 'Receipt photo',
          photos: _photo,
          max: 1,
          hint: widget.cost?.receiptUrl != null ? 'The current photo stays unless you add a new one.' : null,
          onChanged: (p) => setState(() => _photo = p),
        ),
        SheetActions(label: widget.cost == null ? 'Add cost' : 'Save cost', onPressed: _submit, loading: busy, error: error),
      ],
    );
  }
}

// ---------------------------------------------------------------------------
// F5: the job needs an outside party
// ---------------------------------------------------------------------------

Future<void> showRequestDecisionSheet(BuildContext context, int caseId) => showAppSheet(
      context,
      title: 'Needs an outside party',
      description: 'The staff read this and arrange the outside party. The case waits on hold.',
      builder: (_) => _DecisionForm(caseId: caseId),
    );

class _DecisionForm extends ConsumerStatefulWidget {
  const _DecisionForm({required this.caseId});
  final int caseId;

  @override
  ConsumerState<_DecisionForm> createState() => _DecisionFormState();
}

class _DecisionFormState extends _SendState<_DecisionForm> {
  final _description = TextEditingController();
  final _reason = TextEditingController();
  List<PickedPhoto> _photos = [];
  final Map<String, String> _errors = {};

  @override
  void dispose() {
    _description.dispose();
    _reason.dispose();
    super.dispose();
  }

  void _submit() {
    _errors.clear();
    if (_description.text.trim().length < 10) _errors['description'] = 'At least 10 characters.';
    // The API asks 10 for the description and 5 for the reason (RequestDecisionRequestValidator).
    if (_reason.text.trim().length < 5) _errors['reason'] = 'At least 5 characters.';
    if (_photos.isEmpty) _errors['photos'] = 'Add at least one photo.';
    setState(() {});
    if (_errors.isNotEmpty) return;
    send(
      widget.caseId,
      (api) => api.requestDecision(
        widget.caseId,
        _description.text.trim(),
        _reason.text.trim(),
        _photos.map((p) => p.dataUrl).toList(),
      ),
      done: 'Sent to the staff. The case is on hold.',
    );
  }

  @override
  Widget build(BuildContext context) {
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        TextField(
          controller: _description,
          minLines: 3,
          maxLines: 6,
          textCapitalization: TextCapitalization.sentences,
          decoration: InputDecoration(
            labelText: 'What is wrong',
            hintText: 'e.g. Compressor bearing worn, the unit trips on overload after 10 minutes',
            errorText: _errors['description'],
          ),
        ),
        fieldGap,
        TextField(
          controller: _reason,
          minLines: 2,
          maxLines: 5,
          textCapitalization: TextCapitalization.sentences,
          decoration: InputDecoration(
            labelText: 'Why it needs an outside party',
            hintText: 'e.g. The compressor is only sold and fitted by the manufacturer',
            errorText: _errors['reason'],
          ),
        ),
        fieldGap,
        PhotoField(
          label: 'Photos',
          photos: _photos,
          error: _errors['photos'],
          onChanged: (p) => setState(() => _photos = p),
        ),
        SheetActions(label: 'Send to the staff', onPressed: _submit, loading: busy, error: error),
      ],
    );
  }
}

// ---------------------------------------------------------------------------
// TEC-05 Update one task: status, note, photos with captions; a failed checklist item may make a repair case
// ---------------------------------------------------------------------------

/// [initial] = the result to start from (the quick "Fail" of the checklist opens the sheet on Fail).
Future<void> showTaskSheet(BuildContext context, CaseDetail c, CaseTask task, {TaskStatus? initial}) => showAppSheet(
      context,
      title: task.name,
      description: task.description,
      builder: (_) => _TaskForm(c: c, task: task, initial: initial),
    );

class _TaskForm extends ConsumerStatefulWidget {
  const _TaskForm({required this.c, required this.task, this.initial});
  final CaseDetail c;
  final CaseTask task;
  final TaskStatus? initial;

  @override
  ConsumerState<_TaskForm> createState() => _TaskFormState();
}

class _TaskFormState extends _SendState<_TaskForm> {
  late TaskStatus _status = widget.initial ??
      (widget.task.status == TaskStatus.pending || widget.task.status == TaskStatus.moved ? TaskStatus.pass : widget.task.status);
  // Leader 09/12: Update edits the result (e.g. after the staff reopen the work order), as on the web: the last note
  // and the saved photos are shown; on save the note replaces the old ones and the removed photos go.
  late final _note = TextEditingController(text: widget.task.notes.isEmpty ? '' : widget.task.notes.last.note);
  late List<TaskPhoto> _kept = [...widget.task.photos];
  List<PickedPhoto> _photos = [];
  String _failAction = 'fixed_on_site';
  bool _dangerous = false;
  final Map<String, String> _errors = {};

  static const _choices = [TaskStatus.pending, TaskStatus.pass, TaskStatus.fail, TaskStatus.notApplicable];

  @override
  void dispose() {
    _note.dispose();
    super.dispose();
  }

  /// Meeting note 18/11: each new photo is confirmed first, with its caption.
  Future<void> _confirmPhotos(List<PickedPhoto> picked) async {
    for (final p in picked) {
      final caption = TextEditingController();
      final keep = await showDialog<bool>(
        context: context,
        builder: (ctx) => AlertDialog(
          title: const Text('Add this photo?'),
          content: SingleChildScrollView(
            child: Column(
              mainAxisSize: MainAxisSize.min,
              children: [
                ClipRRect(
                  borderRadius: BorderRadius.circular(Radii.control),
                  child: Image.memory(p.bytes, height: 220, fit: BoxFit.cover),
                ),
                fieldGap,
                TextField(
                  controller: caption,
                  maxLength: 200,
                  textCapitalization: TextCapitalization.sentences,
                  decoration: const InputDecoration(labelText: 'Caption', hintText: 'Optional, e.g. Before cleaning'),
                ),
              ],
            ),
          ),
          actions: [
            TextButton(onPressed: () => Navigator.pop(ctx, false), child: const Text('Discard')),
            TextButton(onPressed: () => Navigator.pop(ctx, true), child: const Text('Add photo')),
          ],
        ),
      );
      final text = caption.text.trim();
      caption.dispose();
      if (keep == true && mounted) {
        setState(() => _photos = [..._photos, p.withCaption(text.isEmpty ? null : text)]);
      }
    }
  }

  void _submit() {
    _errors.clear();
    final note = _note.text.trim();
    if (_status == TaskStatus.fail && note.length < 5) _errors['note'] = 'Say what is wrong (at least 5 characters).';
    if (note.length > 1000) _errors['note'] = 'At most 1000 characters.';
    if (_status == TaskStatus.fail && _photos.isEmpty && _kept.isEmpty) {
      _errors['photos'] = 'A failed task needs a photo.';
    }
    setState(() {});
    if (_errors.isNotEmpty) return;
    final c = widget.c;
    final failOnPlan = _status == TaskStatus.fail && c.isPreventive;
    send(
      c.id,
      (api) => api.updateTask(
        c.id,
        widget.task.id,
        status: _status,
        note: note.isEmpty ? null : note,
        photos: [for (final p in _photos) (image: p.dataUrl, caption: p.caption)],
        failAction: failOnPlan ? _failAction : null,
        dangerous: failOnPlan && _failAction == 'create_case' && _dangerous,
        keepPhotoIds: [for (final p in _kept) p.id],
      ),
      done: 'Task updated.',
    );
  }

  @override
  Widget build(BuildContext context) {
    final fail = _status == TaskStatus.fail;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        Text('Status', style: context.text.labelMedium),
        const SizedBox(height: Space.s),
        SegmentedButton<TaskStatus>(
          showSelectedIcon: false,
          segments: [
            for (final s in _choices)
              ButtonSegment(
                value: s,
                tooltip: s.label,
                label: Text(switch (s) {
                  TaskStatus.pending => 'To do',
                  TaskStatus.pass => 'Pass',
                  _ => s.label,
                }, maxLines: 1),
              ),
          ],
          selected: {_status},
          onSelectionChanged: (s) {
            HapticFeedback.selectionClick();
            setState(() => _status = s.first);
          },
        ),
        fieldGap,
        TextField(
          controller: _note,
          minLines: 2,
          maxLines: 6,
          textCapitalization: TextCapitalization.sentences,
          decoration: InputDecoration(
            labelText: fail ? 'What is wrong' : 'Note',
            hintText: fail ? 'e.g. The filter is torn and must be replaced.' : 'Optional: what you did or found.',
            errorText: _errors['note'],
          ),
        ),
        if (fail && widget.c.isPreventive) ...[
          fieldGap,
          RadioGroup<String>(
            groupValue: _failAction,
            onChanged: (v) => setState(() => _failAction = v ?? _failAction),
            child: const Column(
              children: [
                RadioListTile(value: 'fixed_on_site', title: Text('Fixed on the spot'), contentPadding: EdgeInsets.zero),
                RadioListTile(value: 'create_case', title: Text('Needs a repair case'), contentPadding: EdgeInsets.zero),
              ],
            ),
          ),
          if (_failAction == 'create_case')
            CheckboxListTile(
              value: _dangerous,
              contentPadding: EdgeInsets.zero,
              controlAffinity: ListTileControlAffinity.leading,
              title: const Text('Dangerous: make it an emergency'),
              onChanged: (v) => setState(() => _dangerous = v ?? false),
            ),
        ],
        fieldGap,
        PhotoField(
          label: fail && _kept.isEmpty ? 'Photos (required)' : 'Photos',
          saved: [for (final p in _kept) (id: p.id, url: p.url)],
          onRemoveSaved: (id) => setState(() => _kept = _kept.where((p) => p.id != id).toList()),
          photos: _photos,
          error: _errors['photos'],
          hint: 'Up to 5. You can add a caption to each photo.',
          onChanged: (p) => setState(() => _photos = p),
          onPicked: _confirmPhotos,
        ),
        SheetActions(label: 'Save task', onPressed: _submit, loading: busy, error: error),
      ],
    );
  }
}
