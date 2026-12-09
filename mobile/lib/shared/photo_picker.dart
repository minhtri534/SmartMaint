import 'dart:convert';
import 'dart:typed_data';

import 'package:flutter/material.dart';
import 'package:image_picker/image_picker.dart';

import '../app/theme.dart';
import 'app_icons.dart';

/// A photo picked on the phone, kept as a data URL like the web sends (shrunk to 960 px JPEG).
class PickedPhoto {
  const PickedPhoto(this.bytes, this.dataUrl, {this.caption});

  final Uint8List bytes;
  final String dataUrl;
  final String? caption;

  PickedPhoto withCaption(String? caption) => PickedPhoto(bytes, dataUrl, caption: caption);
}

final _picker = ImagePicker();

/// Asks camera or library, then returns the photos (empty when cancelled).
Future<List<PickedPhoto>> pickPhotos(BuildContext context, {required int room}) async {
  if (room <= 0) return const [];
  final source = await showModalBottomSheet<ImageSource>(
    context: context,
    builder: (ctx) => SafeArea(
      child: Padding(
        padding: const EdgeInsets.only(bottom: Space.s),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            ListTile(
              leading: const AppIcon(AppIcons.camera),
              title: const Text('Take a photo'),
              onTap: () => Navigator.pop(ctx, ImageSource.camera),
            ),
            ListTile(
              leading: const AppIcon(AppIcons.gallery),
              title: const Text('Choose from library'),
              onTap: () => Navigator.pop(ctx, ImageSource.gallery),
            ),
          ],
        ),
      ),
    ),
  );
  if (source == null) return const [];
  try {
    final files = source == ImageSource.camera
        ? [?await _picker.pickImage(source: source, maxWidth: 960, maxHeight: 960, imageQuality: 80)]
        : room == 1
            ? [?await _picker.pickImage(source: source, maxWidth: 960, maxHeight: 960, imageQuality: 80)]
            : await _picker.pickMultiImage(maxWidth: 960, maxHeight: 960, imageQuality: 80, limit: room);
    final out = <PickedPhoto>[];
    for (final f in files.take(room)) {
      final bytes = await f.readAsBytes();
      final mime = f.mimeType ?? (f.name.toLowerCase().endsWith('.png') ? 'image/png' : 'image/jpeg');
      out.add(PickedPhoto(bytes, 'data:$mime;base64,${base64Encode(bytes)}'));
    }
    return out;
  } catch (_) {
    if (context.mounted) {
      ScaffoldMessenger.of(context).showSnackBar(
        const SnackBar(content: Text('Could not open the camera or photos. Check the app permissions.')),
      );
    }
    return const [];
  }
}

/// A row of thumbnails with a remove button each and an "Add" tile, up to [max].
class PhotoField extends StatelessWidget {
  const PhotoField({
    super.key,
    required this.label,
    required this.photos,
    required this.onChanged,
    this.max = 5,
    this.hint,
    this.error,
    this.onPicked,
    this.saved = const [],
    this.onRemoveSaved,
  });

  final String label;
  final List<PickedPhoto> photos;
  final ValueChanged<List<PickedPhoto>> onChanged;
  final int max;
  final String? hint;
  final String? error;

  /// When set, new photos go here first (e.g. to confirm each with a caption) instead of straight into the list.
  final Future<void> Function(List<PickedPhoto> picked)? onPicked;

  /// Photos already on the server (url), shown first with their own remove button; they count toward [max].
  final List<({int id, String url})> saved;
  final ValueChanged<int>? onRemoveSaved;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Text(label, style: context.text.labelMedium),
        const SizedBox(height: Space.s),
        Wrap(
          spacing: Space.s,
          runSpacing: Space.s,
          children: [
            for (final s in saved)
              Stack(
                clipBehavior: Clip.none,
                children: [
                  ClipRRect(
                    borderRadius: BorderRadius.circular(Radii.control),
                    child: Image.network(
                      s.url,
                      width: 76,
                      height: 76,
                      fit: BoxFit.cover,
                      errorBuilder: (_, _, _) => Container(
                        width: 76,
                        height: 76,
                        color: c.raised,
                        child: AppIcon(AppIcons.brokenImage, color: c.faint),
                      ),
                    ),
                  ),
                  Positioned(
                    top: -10,
                    right: -10,
                    child: IconButton.filled(
                      tooltip: 'Remove saved photo',
                      iconSize: 14,
                      visualDensity: VisualDensity.compact,
                      style: IconButton.styleFrom(backgroundColor: c.ink, foregroundColor: c.surface),
                      onPressed: () => onRemoveSaved?.call(s.id),
                      icon: const AppIcon(AppIcons.close, size: 14),
                    ),
                  ),
                ],
              ),
            for (var i = 0; i < photos.length; i++)
              Stack(
                clipBehavior: Clip.none,
                children: [
                  ClipRRect(
                    borderRadius: BorderRadius.circular(Radii.control),
                    child: Image.memory(photos[i].bytes, width: 76, height: 76, fit: BoxFit.cover),
                  ),
                  Positioned(
                    top: -10,
                    right: -10,
                    child: IconButton.filled(
                      tooltip: 'Remove photo',
                      iconSize: 14,
                      visualDensity: VisualDensity.compact,
                      style: IconButton.styleFrom(backgroundColor: c.ink, foregroundColor: c.surface),
                      onPressed: () => onChanged([...photos]..removeAt(i)),
                      icon: const AppIcon(AppIcons.close, size: 14),
                    ),
                  ),
                ],
              ),
            if (saved.length + photos.length < max)
              Semantics(
                button: true,
                label: 'Add photo',
                child: InkWell(
                  borderRadius: BorderRadius.circular(Radii.control),
                  onTap: () async {
                    final picked = await pickPhotos(context, room: max - saved.length - photos.length);
                    if (picked.isEmpty) return;
                    if (onPicked != null) {
                      await onPicked!(picked);
                    } else {
                      onChanged([...photos, ...picked]);
                    }
                  },
                  child: Container(
                    width: 76,
                    height: 76,
                    decoration: BoxDecoration(
                      color: c.raised,
                      borderRadius: BorderRadius.circular(Radii.control),
                      border: Border.all(color: error != null ? c.negative : c.border),
                    ),
                    child: Column(
                      mainAxisAlignment: MainAxisAlignment.center,
                      children: [
                        AppIcon(AppIcons.addPhoto, color: c.muted),
                        const SizedBox(height: 2),
                        Text('Add', style: context.text.labelSmall),
                      ],
                    ),
                  ),
                ),
              ),
          ],
        ),
        if (error != null || hint != null)
          Padding(
            padding: const EdgeInsets.only(top: Space.s),
            child: Text(
              error ?? hint!,
              style: context.text.bodySmall?.copyWith(color: error != null ? c.negative : null),
            ),
          ),
      ],
    );
  }
}

/// Server photos in a grid; tap to view full screen.
class PhotoGallery extends StatelessWidget {
  const PhotoGallery({super.key, required this.urls, this.captions});

  final List<String> urls;
  final List<String?>? captions;

  @override
  Widget build(BuildContext context) {
    if (urls.isEmpty) return const SizedBox.shrink();
    return Wrap(
      spacing: Space.s,
      runSpacing: Space.s,
      children: [
        for (var i = 0; i < urls.length; i++)
          Semantics(
            button: true,
            label: captions?[i] ?? 'Open photo ${i + 1}',
            child: GestureDetector(
              onTap: () => Navigator.of(context).push(
                MaterialPageRoute<void>(
                  fullscreenDialog: true,
                  builder: (_) => _PhotoViewer(url: urls[i], caption: captions?[i]),
                ),
              ),
              child: ClipRRect(
                borderRadius: BorderRadius.circular(Radii.control),
                child: Image.network(
                  urls[i],
                  width: 88,
                  height: 88,
                  fit: BoxFit.cover,
                  errorBuilder: (_, _, _) => Container(
                    width: 88,
                    height: 88,
                    color: context.colors.raised,
                    child: AppIcon(AppIcons.brokenImage, color: context.colors.faint),
                  ),
                ),
              ),
            ),
          ),
      ],
    );
  }
}

class _PhotoViewer extends StatelessWidget {
  const _PhotoViewer({required this.url, this.caption});
  final String url;
  final String? caption;

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: Colors.black,
      appBar: AppBar(
        backgroundColor: Colors.black,
        foregroundColor: Colors.white,
        title: caption == null ? null : Text(caption!, style: const TextStyle(color: Colors.white)),
      ),
      body: Center(child: InteractiveViewer(maxScale: 5, child: Image.network(url))),
    );
  }
}
