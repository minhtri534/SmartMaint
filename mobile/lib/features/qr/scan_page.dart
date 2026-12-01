import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:mobile_scanner/mobile_scanner.dart';

import '../../app/theme.dart';
import '../../shared/app_icons.dart';
import '../../core/api_error.dart';
import '../../shared/buttons.dart';
import '../auth/auth_controller.dart';
import '../auth/auth_models.dart';
import '../cases/case_models.dart';
import '../cases/cases_api.dart';

/// The asset id in what a QR label holds: `<web>/qr/assets/<id>` (AST-06), or a bare code "AS-000012".
int? assetIdFromQr(String raw) {
  final m = RegExp(r'/qr/assets/(\d+)').firstMatch(raw);
  if (m != null) return int.tryParse(m.group(1)!);
  return parseAssetCode(raw);
}

/// AST-07 on the phone: scan an asset's QR label with the camera.
/// [pickOnly] = return the asset id to the screen that asked (New request). Otherwise decide like the web's QR landing:
/// a customer → the report form with the room and asset filled in; a technician → one sentence where it is.
class ScanPage extends ConsumerStatefulWidget {
  const ScanPage({super.key, this.pickOnly = false});
  final bool pickOnly;

  @override
  ConsumerState<ScanPage> createState() => _ScanPageState();
}

class _ScanPageState extends ConsumerState<ScanPage> {
  final _controller = MobileScannerController(formats: const [BarcodeFormat.qrCode]);
  bool _handled = false;
  String? _message;
  String? _title;
  bool _loading = false;

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  Future<void> _onDetect(BarcodeCapture capture) async {
    if (_handled) return;
    final raw = capture.barcodes.map((b) => b.rawValue).whereType<String>().firstOrNull;
    if (raw == null) return;
    final id = assetIdFromQr(raw);
    if (id == null) {
      setState(() => _message = 'This is not a SmartMaint asset label.');
      return;
    }
    _handled = true;
    HapticFeedback.mediumImpact();
    await _controller.stop();
    if (!mounted) return;
    if (widget.pickOnly) {
      context.pop(id);
      return;
    }
    setState(() => _loading = true);
    try {
      final asset = await ref.read(casesApiProvider).assetLookup(id);
      if (!mounted) return;
      final role = ref.read(currentUserProvider).role;
      if (asset.isRetired) {
        _show(asset.name, 'This asset was retired, so its label no longer works. Tell the building staff if it is still in place.');
      } else if (role == Role.customer && asset.canReport) {
        context.pushReplacement('/requests/new?roomId=${asset.location.roomId}&assetId=${asset.id}');
      } else {
        _show(
          asset.name,
          role == Role.technician
              ? '${asset.code} is in ${asset.location.line}. New problems are reported by customers or the staff; '
                  'your assigned work is in My work orders.'
              : '${asset.code} is in ${asset.location.line}.',
        );
      }
    } on ApiError catch (e) {
      _show('Unknown label', e.status == 404 ? 'This QR label does not match any asset. Tell the building staff.' : e.message);
    }
  }

  void _show(String title, String text) => setState(() {
        _loading = false;
        _title = title;
        _message = text;
      });

  void _again() {
    setState(() {
      _handled = false;
      _title = null;
      _message = null;
    });
    _controller.start();
  }

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    return Scaffold(
      backgroundColor: Colors.black,
      appBar: AppBar(
        backgroundColor: Colors.black,
        foregroundColor: Colors.white,
        title: const Text('Scan a QR label', style: TextStyle(color: Colors.white)),
        actions: [
          IconButton(
            tooltip: 'Torch',
            onPressed: () => _controller.toggleTorch(),
            icon: const AppIcon(AppIcons.torch),
          ),
        ],
      ),
      body: Stack(
        fit: StackFit.expand,
        children: [
          MobileScanner(
            controller: _controller,
            onDetect: _onDetect,
            errorBuilder: (context, error) => Center(
              child: Padding(
                padding: const EdgeInsets.all(Space.xl),
                child: Text(
                  'The camera is not available. Allow camera access in the phone settings, or type the asset code instead.',
                  textAlign: TextAlign.center,
                  style: context.text.bodyMedium?.copyWith(color: Colors.white),
                ),
              ),
            ),
          ),
          // The frame to aim at.
          IgnorePointer(
            child: Center(
              child: Container(
                width: 240,
                height: 240,
                decoration: BoxDecoration(
                  border: Border.all(color: Colors.white.withValues(alpha: 0.9), width: 2),
                  borderRadius: BorderRadius.circular(Radii.sheet),
                ),
              ),
            ),
          ),
          Positioned(
            left: Space.gutter,
            right: Space.gutter,
            bottom: Space.xl + MediaQuery.paddingOf(context).bottom,
            child: _title != null || _loading
                ? Container(
                    padding: const EdgeInsets.all(Space.l),
                    decoration: BoxDecoration(color: c.surface, borderRadius: BorderRadius.circular(Radii.card)),
                    child: _loading
                        ? const Center(child: CircularProgressIndicator())
                        : Column(
                            mainAxisSize: MainAxisSize.min,
                            crossAxisAlignment: CrossAxisAlignment.stretch,
                            children: [
                              Text(_title!, style: context.text.titleMedium),
                              const SizedBox(height: Space.xs),
                              Text(_message ?? '', style: context.text.bodyMedium),
                              const SizedBox(height: Space.l),
                              SecondaryButton(label: 'Scan another label', onPressed: _again),
                            ],
                          ),
                  )
                : Text(
                    _message ?? 'Point the camera at the QR label on the asset.',
                    textAlign: TextAlign.center,
                    style: context.text.bodyMedium?.copyWith(color: Colors.white),
                  ),
          ),
        ],
      ),
    );
  }
}
