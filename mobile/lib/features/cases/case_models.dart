/*
 * Data shapes of flow F3 (and the F2 / F4 / F5 parts a customer or technician sees), matching the API DTOs
 * (backend Modules/Cases/Dtos, camelCase JSON) and the web's features/cases/types.ts. Only the fields the two mobile
 * roles use are read; the staff-only parts (decision board, outside parties, emergency log) are left out.
 */

import '../../app/theme.dart';

// ---------------------------------------------------------------------------
// Fixed lists
// ---------------------------------------------------------------------------

/// The 10 case statuses ("Need more info" removed 12/10, "Assigned" removed 07/11).
enum CaseStatus {
  pending('Pending', Tone.warning),
  approved('Approved', Tone.neutral),
  accepted('Accepted', Tone.accent),
  inProgress('In progress', Tone.accent),
  onHold('On hold', Tone.warning),
  completed('Completed', Tone.positive),
  closed('Closed', Tone.neutral),
  reopened('Reopened', Tone.negative),
  rejected('Rejected', Tone.neutral),
  cancelled('Cancelled', Tone.neutral);

  const CaseStatus(this.label, this.tone);
  final String label;
  final Tone tone;

  static CaseStatus parse(String v) => switch (v) {
        'in_progress' => inProgress,
        'on_hold' => onHold,
        _ => CaseStatus.values.firstWhere((s) => s.name == v, orElse: () => pending),
      };

  /// Finished: nobody has to act any more.
  bool get isFinal => this == closed || this == rejected || this == cancelled;
}

enum Urgency {
  emergency('Emergency', 'Danger to people or the building'),
  high('High', 'A whole room or service is down'),
  normal('Normal', 'Something is broken but work can go on'),
  low('Low', 'Cosmetic or can wait');

  const Urgency(this.label, this.hint);
  final String label;
  final String hint;

  static Urgency parse(String? v) => Urgency.values.firstWhere((u) => u.name == v, orElse: () => normal);

  /// Only printed when above Normal (web rule U4).
  bool get isRaised => this == emergency || this == high;
}

enum HoldReason {
  waitingParts('waiting_parts', 'Waiting for parts'),
  waitingCustomer('waiting_customer', 'Waiting for the customer (access, appointment)'),
  waitingStaffDecision('waiting_staff_decision', 'Waiting for the staff’s decision (repair or replace)'),
  waitingThirdParty('waiting_third_party', 'Waiting for an outside party');

  const HoldReason(this.api, this.label);
  final String api;
  final String label;

  static HoldReason? parse(String? v) => HoldReason.values.where((h) => h.api == v).firstOrNull;
}

/// What the signed-in user may do; the SERVER decides which (CaseDetail.allowedActions).
enum CaseAction {
  cancel,
  accept,
  decline,
  start,
  hold,
  resume,
  complete,
  rate,
  reportNotFixed,
  logHours,
  addCost,
  editOwnCost,
  updateTask,
  requestDecision,
  other;

  static CaseAction parse(String v) => switch (v) {
        'report_not_fixed' => reportNotFixed,
        'log_hours' => logHours,
        'add_cost' => addCost,
        'edit_own_cost' => editOwnCost,
        'update_task' => updateTask,
        'request_decision' => requestDecision,
        _ => CaseAction.values.firstWhere((a) => a.name == v, orElse: () => other),
      };
}

enum TaskStatus {
  pending('pending', 'Not done', Tone.neutral),
  pass('pass', 'Successful', Tone.positive),
  fail('fail', 'Fail', Tone.negative),
  notApplicable('not_applicable', 'N/A', Tone.neutral),
  moved('moved', 'Moved to the new case', Tone.warning);

  const TaskStatus(this.api, this.label, this.tone);
  final String api;
  final String label;
  final Tone tone;

  static TaskStatus parse(String v) => TaskStatus.values.firstWhere((t) => t.api == v, orElse: () => pending);

  bool get isDone => this != pending && this != moved;
}

// ---------------------------------------------------------------------------
// Small parts
// ---------------------------------------------------------------------------

int _id(dynamic v) => (v as num).toInt();
List<Map<String, dynamic>> _list(dynamic v) => v == null ? const [] : (v as List).cast<Map<String, dynamic>>();

class PersonRef {
  const PersonRef(this.id, this.fullName);
  final int id;
  final String fullName;

  static PersonRef? fromJson(dynamic j) =>
      j == null ? null : PersonRef(_id(j['id']), j['fullName'] as String);
}

class CaseRef {
  const CaseRef(this.id, this.code);
  final int id;
  final String code;

  static CaseRef? fromJson(dynamic j) => j == null ? null : CaseRef(_id(j['id']), j['code'] as String);
}

/// Where the problem is (building → floor → room).
class CaseLocation {
  const CaseLocation({
    required this.buildingId,
    required this.buildingName,
    required this.floorName,
    required this.roomId,
    required this.roomName,
  });

  final int buildingId;
  final String buildingName;
  final String floorName;
  final int roomId;
  final String roomName;

  String get line => '$buildingName · $floorName · $roomName';

  factory CaseLocation.fromJson(Map<String, dynamic> j) => CaseLocation(
        buildingId: _id(j['buildingId']),
        buildingName: j['buildingName'] as String,
        floorName: j['floorName'] as String,
        roomId: _id(j['roomId']),
        roomName: j['roomName'] as String,
      );
}

class CaseAsset {
  const CaseAsset({required this.id, required this.name, required this.typeName, required this.categoryName});
  final int id;
  final String name;
  final String typeName;
  final String categoryName;

  /// AS-000012, as printed on the label.
  String get code => 'AS-${id.toString().padLeft(6, '0')}';

  static CaseAsset? fromJson(dynamic j) => j == null
      ? null
      : CaseAsset(
          id: _id(j['id']),
          name: j['name'] as String,
          typeName: (j['typeName'] ?? '') as String,
          categoryName: (j['categoryName'] ?? '') as String,
        );
}

class EmergencyInfo {
  const EmergencyInfo({required this.startedAt, this.acknowledgedAt, this.mergedInto});
  final String startedAt;
  final String? acknowledgedAt;
  final CaseRef? mergedInto;

  static EmergencyInfo? fromJson(dynamic j) => j == null
      ? null
      : EmergencyInfo(
          startedAt: j['startedAt'] as String,
          acknowledgedAt: j['acknowledgedAt'] as String?,
          mergedInto: CaseRef.fromJson(j['mergedInto']),
        );
}

// ---------------------------------------------------------------------------
// Case
// ---------------------------------------------------------------------------

/// One row of GET /api/cases (the server filters by role: own + followed cases / own work orders).
class CaseSummary {
  CaseSummary.fromJson(Map<String, dynamic> j)
      : id = _id(j['id']),
        code = j['code'] as String,
        title = (j['title'] ?? '') as String,
        status = CaseStatus.parse(j['status'] as String),
        urgency = Urgency.parse(j['urgency'] as String?),
        serviceTypeId = _id(j['serviceTypeId'] ?? 0),
        serviceTypeName = (j['serviceTypeName'] ?? '') as String,
        location = CaseLocation.fromJson(j['location'] as Map<String, dynamic>),
        requester = PersonRef.fromJson(j['requester']),
        staff = PersonRef.fromJson(j['staff']),
        technician = PersonRef.fromJson(j['technician']),
        submittedAt = j['submittedAt'] as String,
        dueAt = j['dueAt'] as String?,
        slaStartedAt = j['slaStartedAt'] as String?,
        completedAt = j['completedAt'] as String?,
        isEmergencyFlow = j['isEmergencyFlow'] as bool? ?? false,
        isPreventive = j['isPreventive'] as bool? ?? false,
        isSurvey = j['isSurvey'] as bool? ?? false,
        emergency = EmergencyInfo.fromJson(j['emergency']),
        holdReason = HoldReason.parse(j['holdReason'] as String?),
        plannedStartAt = j['plannedStartAt'] as String?,
        plannedEndAt = j['plannedEndAt'] as String?,
        expectedDueAt = j['expectedDueAt'] as String?,
        asset = CaseAsset.fromJson(j['asset']),
        duplicateOf = CaseRef.fromJson(j['duplicateOf']);

  final int id;
  final String code;
  final String title;
  final CaseStatus status;
  final Urgency urgency;
  final int serviceTypeId;
  final String serviceTypeName;
  final CaseLocation location;
  final PersonRef? requester;
  final PersonRef? staff;
  final PersonRef? technician;
  final String submittedAt;

  /// SLA deadline = start of work + the urgency's SLA hours. Empty until the technician starts.
  final String? dueAt;
  final String? slaStartedAt;
  final String? completedAt;
  final bool isEmergencyFlow;
  final bool isPreventive;
  final bool isSurvey;
  final EmergencyInfo? emergency;
  final HoldReason? holdReason;

  /// Meeting 07/11: when the staff plans the work (not the SLA deadline).
  final String? plannedStartAt;
  final String? plannedEndAt;

  /// Until work starts: planned start + SLA hours. Only informs.
  final String? expectedDueAt;
  final CaseAsset? asset;
  final CaseRef? duplicateOf;
}

class CasePhoto {
  const CasePhoto(this.id, this.url, this.kind);
  final int id;
  final String url;

  /// report / before / after / assessment
  final String kind;
}

class StatusChange {
  const StatusChange({required this.at, this.from, required this.to, this.by, this.reason});
  final String at;
  final CaseStatus? from;
  final CaseStatus to;
  final PersonRef? by;
  final String? reason;
}

class TaskNote {
  const TaskNote(this.note, this.at);
  final String note;
  final String at;
}

class TaskPhoto {
  const TaskPhoto(this.url, this.caption);
  final String url;
  final String? caption;
}

/// A task of a case: a checklist item of a work order (F2), or a task the staff wrote on approval.
class CaseTask {
  CaseTask.fromJson(Map<String, dynamic> j)
      : id = _id(j['id']),
        name = j['name'] as String,
        description = j['description'] as String?,
        status = TaskStatus.parse(j['status'] as String),
        notes = _list(j['notes']).map((n) => TaskNote(n['note'] as String, n['at'] as String)).toList(),
        photos = _list(j['photos']).map((p) => TaskPhoto(p['url'] as String, p['caption'] as String?)).toList(),
        repairCase = j['repairCaseId'] == null
            ? null
            : CaseRef(_id(j['repairCaseId']), (j['repairCaseCode'] ?? '') as String),
        doneBy = j['doneBy'] as String?,
        doneAt = j['doneAt'] as String?;

  final int id;
  final String name;
  final String? description;
  final TaskStatus status;
  final List<TaskNote> notes;
  final List<TaskPhoto> photos;
  final CaseRef? repairCase;

  /// technician / third_party
  final String? doneBy;
  final String? doneAt;

  bool get byOutsideParty => doneBy == 'third_party';
}

/// A cost line; a technician may edit only the ones they added.
class Cost {
  Cost.fromJson(Map<String, dynamic> j)
      : id = _id(j['id']),
        name = j['name'] as String,
        description = j['description'] as String?,
        amount = (j['amount'] as num).toInt(),
        receiptCode = j['receiptCode'] as String?,
        receiptUrl = j['receiptUrl'] as String?,
        addedById = j['addedById'] == null ? null : _id(j['addedById']);

  final int id;
  final String name;
  final String? description;
  final int amount;
  final String? receiptCode;
  final String? receiptUrl;
  final int? addedById;
}

class Rating {
  const Rating(this.stars, this.comment, this.ratedAt);
  final int stars;
  final String? comment;
  final String ratedAt;
}

class RepairReport {
  const RepairReport(this.rootCause, this.partsUsed, this.laborHours);
  final String rootCause;
  final String? partsUsed;
  final double laborHours;
}

class Assessment {
  const Assessment(this.condition, this.cause, this.assessedAt);
  final String condition;
  final String cause;
  final String assessedAt;
}

/// GET /api/cases/{id}
class CaseDetail extends CaseSummary {
  // ignore: use_super_parameters — j is read by the initializers below
  CaseDetail.fromJson(Map<String, dynamic> j)
      : description = (j['description'] ?? '') as String,
        previousCase = CaseRef.fromJson(j['previousCase']),
        nextCase = CaseRef.fromJson(j['nextCase']),
        followers = _list(j['followers']).map((f) => PersonRef.fromJson(f)!).toList(),
        photos = _list(j['photos'])
            .map((p) => CasePhoto(_id(p['id']), p['url'] as String, (p['kind'] ?? 'report') as String))
            .toList(),
        history = _list(j['history'])
            .map(
              (h) => StatusChange(
                at: h['at'] as String,
                from: h['from'] == null ? null : CaseStatus.parse(h['from'] as String),
                to: CaseStatus.parse(h['to'] as String),
                by: PersonRef.fromJson(h['by']),
                reason: h['reason'] as String?,
              ),
            )
            .toList(),
        repairReport = j['repairReport'] == null
            ? null
            : RepairReport(
                j['repairReport']['rootCause'] as String,
                j['repairReport']['partsUsed'] as String?,
                (j['repairReport']['laborHours'] as num).toDouble(),
              ),
        rating = j['rating'] == null
            ? null
            : Rating(
                (j['rating']['stars'] as num).toInt(),
                j['rating']['comment'] as String?,
                j['rating']['ratedAt'] as String,
              ),
        expectedResumeOn = j['hold']?['expectedResumeOn'] as String?,
        costs = j['costs'] == null ? null : _list(j['costs']).map(Cost.fromJson).toList(),
        totalCost = (j['totalCost'] as num?)?.toInt(),
        workedHours = (j['workedHours'] as num?)?.toDouble(),
        clockStartedAt = j['clockStartedAt'] as String?,
        notFixedReason = j['notFixed']?['reason'] as String?,
        notFixedAt = j['notFixed']?['reportedAt'] as String?,
        tasks = _list(j['tasks']).map(CaseTask.fromJson).toList(),
        assessment = j['assessment'] == null
            ? null
            : Assessment(
                j['assessment']['condition'] as String,
                j['assessment']['cause'] as String,
                j['assessment']['assessedAt'] as String,
              ),
        allowedActions = ((j['allowedActions'] ?? const []) as List).map((a) => CaseAction.parse('$a')).toSet(),
        super.fromJson(j);

  final String description;
  final CaseRef? previousCase;
  final CaseRef? nextCase;
  final List<PersonRef> followers;
  final List<CasePhoto> photos;
  final List<StatusChange> history;

  /// Empty for the customer (meeting 07/11).
  final RepairReport? repairReport;
  final Rating? rating;
  final String? expectedResumeOn;

  /// Null for the customer.
  final List<Cost>? costs;
  final int? totalCost;
  final double? workedHours;

  /// When the running work clock started (empty when stopped).
  final String? clockStartedAt;
  final String? notFixedReason;
  final String? notFixedAt;

  /// Empty for the customer.
  final List<CaseTask> tasks;
  final Assessment? assessment;
  final Set<CaseAction> allowedActions;

  bool can(CaseAction a) => allowedActions.contains(a);

  /// "2 of 3 done".
  String get taskProgress => '${tasks.where((t) => t.status.isDone).length} of ${tasks.length} done';

  /// Work hours so far: the stopped total plus the running stretch.
  double workedHoursAt(DateTime now) {
    final started = clockStartedAt == null ? null : DateTime.tryParse(clockStartedAt!);
    final running = started == null ? 0.0 : now.difference(started).inSeconds / 3600;
    final total = (workedHours ?? 0) + running;
    return total < 0 ? 0 : total;
  }
}

// ---------------------------------------------------------------------------
// Reference data for the New request form
// ---------------------------------------------------------------------------

/// A fault category; [assetTypeId] null = it applies to every asset type.
class ServiceType {
  ServiceType.fromJson(Map<String, dynamic> j)
      : id = _id(j['id']),
        groupName = (j['groupName'] ?? '') as String,
        name = j['name'] as String,
        assetTypeId = j['assetTypeId'] == null ? null : _id(j['assetTypeId']);

  final int id;
  final String groupName;
  final String name;
  final int? assetTypeId;

  String get fullName => groupName.isEmpty ? name : '$groupName · $name';
}

class Room {
  const Room(this.id, this.name);
  final int id;
  final String name;
}

class Floor {
  const Floor(this.id, this.name, this.rooms);
  final int id;
  final String name;
  final List<Room> rooms;
}

class Building {
  Building.fromJson(Map<String, dynamic> j)
      : id = _id(j['id']),
        name = j['name'] as String,
        floors = _list(j['floors'])
            .map(
              (f) => Floor(
                _id(f['id']),
                f['name'] as String,
                _list(f['rooms']).map((r) => Room(_id(r['id']), r['name'] as String)).toList(),
              ),
            )
            .toList();

  final int id;
  final String name;
  final List<Floor> floors;
}

class AssetRef {
  AssetRef.fromJson(Map<String, dynamic> j)
      : id = _id(j['id']),
        name = j['name'] as String,
        roomId = _id(j['roomId']),
        typeId = _id(j['typeId']);

  final int id;
  final String name;
  final int roomId;
  final int typeId;

  String get code => 'AS-${id.toString().padLeft(6, '0')}';
}

/// GET /api/asset-register/{id}/qr-target — the asset behind a code or a QR label.
class AssetLookup {
  AssetLookup.fromJson(Map<String, dynamic> j)
      : id = _id(j['id']),
        name = j['name'] as String,
        typeId = _id(j['typeId']),
        location = CaseLocation.fromJson(j['location'] as Map<String, dynamic>),
        isRetired = j['isRetired'] as bool? ?? false,
        canReport = j['canReport'] as bool? ?? false;

  final int id;
  final String name;
  final int typeId;
  final CaseLocation location;
  final bool isRetired;
  final bool canReport;

  String get code => 'AS-${id.toString().padLeft(6, '0')}';
}

/// POST /api/ai/request-suggestion. available = false: no AI right now.
class RequestSuggestion {
  RequestSuggestion.fromJson(Map<String, dynamic> j)
      : available = j['available'] as bool? ?? false,
        serviceTypeId = j['serviceTypeId'] == null ? null : _id(j['serviceTypeId']),
        urgency = j['urgency'] == null ? null : Urgency.parse(j['urgency'] as String),
        tips = ((j['tips'] ?? const []) as List).map((t) => '$t').toList();

  RequestSuggestion.rules(this.serviceTypeId, this.tips)
      : available = false,
        urgency = null;

  final bool available;
  final int? serviceTypeId;
  final Urgency? urgency;
  final List<String> tips;
}

/// "AS-000012", "as12", "12" → 12. Null when it is not an asset code.
int? parseAssetCode(String text) {
  final m = RegExp(r'^\s*(?:as-?)?0*(\d{1,9})\s*$', caseSensitive: false).firstMatch(text);
  final n = m == null ? null : int.tryParse(m.group(1)!);
  return n == null || n == 0 ? null : n;
}
