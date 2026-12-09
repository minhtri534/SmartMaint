import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/api_client.dart';
import '../auth/auth_controller.dart';
import 'case_models.dart';

/// One function per endpoint of CasesController / CatalogController that a customer or technician calls
/// (the web's features/cases/api.ts). Status changes return the updated case.
class CasesApi {
  const CasesApi(this._api);
  final ApiClient _api;

  CaseDetail _detail(dynamic d) => CaseDetail.fromJson(d as Map<String, dynamic>);

  // Reference data for the New request form
  /// GET /api/service-types
  Future<List<ServiceType>> serviceTypes() => _api.get(
        '/service-types',
        parse: (d) => (d as List).cast<Map<String, dynamic>>().map(ServiceType.fromJson).toList(),
      );

  /// GET /api/buildings — every building (meeting note 18/11: a customer may report in any building)
  Future<List<Building>> buildings() => _api.get(
        '/buildings',
        parse: (d) => (d as List).cast<Map<String, dynamic>>().map(Building.fromJson).toList(),
      );

  /// GET /api/assets?roomId=
  Future<List<AssetRef>> assets(int roomId) => _api.get(
        '/assets',
        query: {'roomId': roomId},
        parse: (d) => (d as List).cast<Map<String, dynamic>>().map(AssetRef.fromJson).toList(),
      );

  /// GET /api/asset-register/{id}/qr-target — the asset behind a typed code or a scanned label (AST-07)
  Future<AssetLookup> assetLookup(int id) =>
      _api.get('/asset-register/$id/qr-target', parse: (d) => AssetLookup.fromJson(d as Map<String, dynamic>));

  // Cases: the server filters by role (B3)
  /// GET /api/cases — every page; the screens count and filter the whole list themselves
  Future<List<CaseSummary>> list() async {
    const pageSize = 100;
    final items = <CaseSummary>[];
    for (var page = 1;; page++) {
      final (rows, total) = await _api.get(
        '/cases',
        query: {'page': page, 'pageSize': pageSize},
        parse: (d) => (
          ((d as Map)['items'] as List).cast<Map<String, dynamic>>().map(CaseSummary.fromJson).toList(),
          (d['totalCount'] as num).toInt(),
        ),
      );
      items.addAll(rows);
      if (rows.length < pageSize || items.length >= total) return items;
    }
  }

  /// GET /api/cases/{id}
  Future<CaseDetail> get(int id) => _api.get('/cases/$id', parse: _detail);

  /// POST /api/cases — EMP-02 (photos as data URLs)
  Future<CaseDetail> create({
    required String title,
    required String description,
    required int serviceTypeId,
    required int roomId,
    required int? assetId,
    required List<String> photos,
    required Urgency urgency,
  }) =>
      _api.post(
        '/cases',
        body: {
          'title': title,
          'description': description,
          'serviceTypeId': serviceTypeId,
          'roomId': roomId,
          'assetId': assetId,
          'photos': photos,
          'urgency': urgency.name,
        },
        parse: _detail,
      );

  /// POST /api/ai/request-suggestion — the AI's category for the description; never changes data
  Future<RequestSuggestion> requestSuggestion(String description) => _api.post(
        '/ai/request-suggestion',
        body: {'description': description},
        timeout: const Duration(seconds: 40),
        parse: (d) => RequestSuggestion.fromJson(d as Map<String, dynamic>),
      );

  // Customer
  /// POST /api/cases/{id}/cancel — DLG-12, while Pending
  Future<CaseDetail> cancel(int id, String reason) =>
      _api.post('/cases/$id/cancel', body: {'reason': reason}, parse: _detail);

  /// POST /api/cases/{id}/rating — DLG-14
  Future<CaseDetail> rate(int id, int stars, String comment) =>
      _api.post('/cases/$id/rating', body: {'stars': stars, 'comment': comment}, parse: _detail);

  /// POST /api/cases/{id}/not-fixed — within 7 days of closing
  Future<CaseDetail> reportNotFixed(int id, String reason) =>
      _api.post('/cases/$id/not-fixed', body: {'reason': reason}, parse: _detail);

  // Technician
  /// POST /api/cases/{id}/accept
  Future<CaseDetail> accept(int id) => _api.post('/cases/$id/accept', parse: _detail);

  /// POST /api/cases/{id}/decline — DLG-09
  Future<CaseDetail> decline(int id, String reason) =>
      _api.post('/cases/$id/decline', body: {'reason': reason}, parse: _detail);

  /// POST /api/cases/{id}/start — the SLA clock starts here
  Future<CaseDetail> start(int id) => _api.post('/cases/$id/start', parse: _detail);

  /// POST /api/cases/{id}/hold — meeting 07/11: no reason, no date; the work clock stops
  Future<CaseDetail> hold(int id) => _api.post('/cases/$id/hold', parse: _detail);

  /// POST /api/cases/{id}/resume
  Future<CaseDetail> resume(int id) => _api.post('/cases/$id/resume', parse: _detail);

  /// POST /api/cases/{id}/complete — DLG-11, nothing to fill in
  Future<CaseDetail> complete(int id) => _api.post('/cases/$id/complete', body: const <String, dynamic>{}, parse: _detail);

  /// PUT /api/cases/{id}/hours — the technician types the total work hours
  Future<CaseDetail> logHours(int id, double hours) =>
      _api.put('/cases/$id/hours', body: {'hours': hours}, parse: _detail);

  /// POST /api/cases/{id}/costs, or PUT /api/cases/{id}/costs/{costId} to correct an own line
  Future<CaseDetail> saveCost(
    int id, {
    int? costId,
    required String name,
    required String? description,
    required int amount,
    required String? receiptCode,
    required String? receiptPhoto,
  }) {
    final body = {
      'name': name,
      'description': description,
      'amount': amount,
      'receiptCode': receiptCode,
      'receiptPhoto': receiptPhoto,
    };
    return costId == null
        ? _api.post('/cases/$id/costs', body: body, parse: _detail)
        : _api.put('/cases/$id/costs/$costId', body: body, parse: _detail);
  }

  /// POST /api/cases/{id}/tasks/{taskId} — TEC-05
  Future<CaseDetail> updateTask(
    int id,
    int taskId, {
    required TaskStatus status,
    required String? note,
    required List<({String image, String? caption})> photos,
    required String? failAction,
    required bool dangerous,
    // Leader 09/12: the form edits the result, as on the web — the saved photos kept; the note replaces the old ones.
    // Null (the quick result buttons) = only the status changes; the note and photos stay.
    List<int>? keepPhotoIds,
  }) =>
      _api.post(
        '/cases/$id/tasks/$taskId',
        body: {
          'status': status.api,
          'note': note,
          'photos': [
            for (final p in photos) {'image': p.image, 'caption': p.caption},
          ],
          'failAction': failAction,
          'dangerous': dangerous,
          'keepPhotoIds': ?keepPhotoIds,
        },
        parse: _detail,
      );

  /// POST /api/cases/{id}/request-decision — F5 steps ①–②: the job needs an outside party
  Future<CaseDetail> requestDecision(int id, String description, String reason, List<String> photos) => _api.post(
        '/cases/$id/request-decision',
        body: {'description': description, 'reason': reason, 'photos': photos},
        parse: _detail,
      );
}

final casesApiProvider = Provider<CasesApi>((ref) => CasesApi(ref.watch(apiClientProvider)));

/// The role's whole case list (own + followed requests / own work orders). Read again whenever another account
/// signs in, so one person's list is never shown to the next (bug seen 01/12: customer → technician showed nothing).
final casesProvider = FutureProvider<List<CaseSummary>>((ref) {
  ref.watch(authProvider.select((s) => s.user?.id));
  return ref.watch(casesApiProvider).list();
});

final caseDetailProvider =
    FutureProvider.autoDispose.family<CaseDetail, int>((ref, id) => ref.watch(casesApiProvider).get(id));

final serviceTypesProvider =
    FutureProvider.autoDispose<List<ServiceType>>((ref) => ref.watch(casesApiProvider).serviceTypes());

final buildingsProvider = FutureProvider.autoDispose<List<Building>>((ref) => ref.watch(casesApiProvider).buildings());

final assetsProvider =
    FutureProvider.autoDispose.family<List<AssetRef>, int>((ref, roomId) => ref.watch(casesApiProvider).assets(roomId));

/// Runs a case action and refreshes the list and that case (the web's useCaseMutation).
Future<CaseDetail> runCaseAction(WidgetRef ref, int id, Future<CaseDetail> Function(CasesApi api) call) async {
  final updated = await call(ref.read(casesApiProvider));
  ref.invalidate(casesProvider);
  ref.invalidate(caseDetailProvider(id));
  return updated;
}
