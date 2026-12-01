import 'package:flutter/material.dart';

import '../app/theme.dart';
import 'app_icons.dart';

class PickerOption<T> {
  const PickerOption(this.value, this.label, {this.sub});
  final T value;
  final String label;
  final String? sub;
}

/// A form field that opens a list in a bottom sheet (choices over typing; a search box when the list is long).
class PickerField<T> extends StatelessWidget {
  const PickerField({
    super.key,
    required this.label,
    required this.options,
    required this.value,
    required this.onChanged,
    this.error,
    this.hint,
    this.enabled = true,
    this.emptyText = 'Nothing to choose.',
  });

  final String label;
  final List<PickerOption<T>> options;
  final T? value;
  final ValueChanged<T> onChanged;
  final String? error;
  final String? hint;
  final bool enabled;
  final String emptyText;

  @override
  Widget build(BuildContext context) {
    final selected = options.where((o) => o.value == value).firstOrNull;
    return InkWell(
      borderRadius: BorderRadius.circular(Radii.control),
      onTap: enabled ? () => _open(context) : null,
      child: InputDecorator(
        isEmpty: selected == null,
        decoration: InputDecoration(
          labelText: label,
          hintText: 'Choose…',
          helperText: hint,
          errorText: error,
          enabled: enabled,
          suffixIcon: const Padding(padding: EdgeInsets.all(12), child: AppIcon(AppIcons.expand, size: 20)),
        ),
        child: selected == null
            ? null
            : Text(selected.label, maxLines: 2, overflow: TextOverflow.ellipsis, style: context.text.bodyLarge),
      ),
    );
  }

  Future<void> _open(BuildContext context) async {
    final picked = await showModalBottomSheet<PickerOption<T>>(
      context: context,
      isScrollControlled: true,
      useSafeArea: true,
      builder: (ctx) => _PickerSheet<T>(title: label, options: options, value: value, emptyText: emptyText),
    );
    if (picked != null) onChanged(picked.value);
  }
}

class _PickerSheet<T> extends StatefulWidget {
  const _PickerSheet({required this.title, required this.options, required this.value, required this.emptyText});

  final String title;
  final List<PickerOption<T>> options;
  final T? value;
  final String emptyText;

  @override
  State<_PickerSheet<T>> createState() => _PickerSheetState<T>();
}

class _PickerSheetState<T> extends State<_PickerSheet<T>> {
  String _query = '';

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final q = _query.toLowerCase();
    final shown = widget.options
        .where((o) => q.isEmpty || o.label.toLowerCase().contains(q) || (o.sub ?? '').toLowerCase().contains(q))
        .toList();
    return Padding(
      padding: EdgeInsets.only(bottom: MediaQuery.viewInsetsOf(context).bottom),
      child: ConstrainedBox(
        constraints: BoxConstraints(maxHeight: MediaQuery.sizeOf(context).height * 0.8),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Padding(
              padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.m),
              child: Text(widget.title, style: context.text.titleLarge),
            ),
            if (widget.options.length > 8)
              Padding(
                padding: const EdgeInsets.fromLTRB(Space.gutter, 0, Space.gutter, Space.s),
                child: TextField(
                  autofocus: false,
                  decoration: const InputDecoration(hintText: 'Search', prefixIcon: Padding(padding: EdgeInsets.all(12), child: AppIcon(AppIcons.search, size: 20))),
                  onChanged: (v) => setState(() => _query = v.trim()),
                ),
              ),
            Flexible(
              child: shown.isEmpty
                  ? Padding(
                      padding: const EdgeInsets.all(Space.xl),
                      child: Text(widget.emptyText, textAlign: TextAlign.center, style: context.text.bodyMedium?.copyWith(color: c.muted)),
                    )
                  : ListView.builder(
                      shrinkWrap: true,
                      itemCount: shown.length,
                      itemBuilder: (_, i) {
                        final o = shown[i];
                        final on = o.value == widget.value;
                        return ListTile(
                          minTileHeight: Space.minTouch + 4,
                          title: Text(o.label),
                          subtitle: o.sub == null ? null : Text(o.sub!),
                          trailing: on ? AppIcon(AppIcons.check, color: c.accent) : null,
                          selected: on,
                          selectedColor: c.ink,
                          onTap: () => Navigator.pop(context, o),
                        );
                      },
                    ),
            ),
            SizedBox(height: Space.s + MediaQuery.paddingOf(context).bottom),
          ],
        ),
      ),
    );
  }
}
