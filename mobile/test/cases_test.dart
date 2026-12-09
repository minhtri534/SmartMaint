import 'package:flutter_test/flutter_test.dart';
import 'package:smartmaint_mobile/core/format.dart';
import 'package:smartmaint_mobile/features/cases/case_models.dart';
import 'package:smartmaint_mobile/features/cases/sla.dart';
import 'package:smartmaint_mobile/features/qr/scan_page.dart';

/// A case row as GET /api/cases returns it (camelCase, enums in snake_case).
Map<String, dynamic> row({
  String status = 'in_progress',
  String? dueAt,
  String? slaStartedAt,
  String? completedAt,
}) =>
    {
      'id': 12,
      'code': 'CS-000012',
      'title': 'Air conditioner not cooling',
      'status': status,
      'urgency': 'high',
      'serviceTypeId': 3,
      'serviceTypeName': 'Air conditioning · Not cooling',
      'location': {'buildingId': 1, 'buildingName': 'Sunrise Tower', 'floorName': 'Floor 5', 'roomId': 7, 'roomName': '502'},
      'requester': {'id': 4, 'fullName': 'Lan Nguyen'},
      'staff': null,
      'technician': {'id': 9, 'fullName': 'Minh Tran'},
      'submittedAt': '2026-11-20T01:00:00Z',
      'dueAt': dueAt,
      'slaStartedAt': slaStartedAt,
      'completedAt': completedAt,
      'isEmergencyFlow': false,
      'isPreventive': false,
      'emergency': null,
      'holdReason': null,
      'plannedStartAt': null,
      'plannedEndAt': null,
      'expectedDueAt': null,
      'asset': null,
      'duplicateOf': null,
    };

void main() {
  group('CaseSummary.fromJson', () {
    test('Normal: reads a row with snake_case enums', () {
      final c = CaseSummary.fromJson(row());
      expect(c.status, CaseStatus.inProgress);
      expect(c.urgency, Urgency.high);
      expect(c.location.line, 'Sunrise Tower · Floor 5 · 502');
      expect(c.technician?.fullName, 'Minh Tran');
    });

    test('Abnormal: an unknown status falls back to Pending instead of crashing', () {
      expect(CaseSummary.fromJson(row(status: 'something_new')).status, CaseStatus.pending);
    });

    test('Boundary: CaseDetail keeps the server allowedActions and ignores unknown ones', () {
      final d = CaseDetail.fromJson({
        ...row(),
        'description': 'Warm air since Monday',
        'followers': <dynamic>[],
        'photos': <dynamic>[],
        'history': <dynamic>[],
        'tasks': <dynamic>[],
        'allowedActions': ['hold', 'complete', 'log_hours', 'add_cost', 'some_future_action'],
      });
      expect(d.can(CaseAction.hold), isTrue);
      expect(d.can(CaseAction.logHours), isTrue);
      expect(d.can(CaseAction.accept), isFalse);
      expect(d.allowedActions, contains(CaseAction.other));
    });

    // 09/12: the task form sends the kept photo ids back, so each saved photo must keep its id.
    test('Normal: a task photo keeps its id, url and caption', () {
      final t = CaseTask.fromJson({
        'id': 5,
        'name': 'Check the remote',
        'status': 'pass',
        'notes': [
          {'note': 'Display was dim', 'at': '2026-12-09T05:00:00Z'},
        ],
        'photos': [
          {'id': 41, 'url': 'https://x/a.jpg', 'caption': 'Before'},
        ],
      });
      expect(t.photos.single.id, 41);
      expect(t.photos.single.caption, 'Before');
      expect(t.notes.last.note, 'Display was dim');
    });

    test('Boundary: a photo from an older API without an id reads as 0', () {
      final t = CaseTask.fromJson({
        'id': 5,
        'name': 'Check the remote',
        'status': 'pass',
        'notes': <dynamic>[],
        'photos': [
          {'url': 'https://x/a.jpg', 'caption': null},
        ],
      });
      expect(t.photos.single.id, 0);
    });
  });

  group('slaOf', () {
    final start = DateTime.utc(2026, 11, 20, 1);
    final due = start.add(const Duration(hours: 8));

    test('Normal: running before the deadline', () {
      final c = CaseSummary.fromJson(row(dueAt: due.toIso8601String(), slaStartedAt: start.toIso8601String()));
      final sla = slaOf(c, start.add(const Duration(hours: 4)));
      expect(sla.state, SlaState.running);
      expect(sla.used, closeTo(0.5, 0.001));
    });

    test('Abnormal: no deadline until work starts', () {
      expect(slaOf(CaseSummary.fromJson(row(status: 'approved'))).state, SlaState.waiting);
    });

    test('Boundary: exactly at the deadline is not overdue, one second later is', () {
      final c = CaseSummary.fromJson(row(dueAt: due.toIso8601String(), slaStartedAt: start.toIso8601String()));
      expect(isOverdue(c, due), isFalse);
      expect(isOverdue(c, due.add(const Duration(seconds: 1))), isTrue);
    });
  });

  group('asset codes and QR labels', () {
    test('Normal: the label URL and the printed code give the asset id', () {
      expect(assetIdFromQr('https://smartmaint-one.vercel.app/qr/assets/12'), 12);
      expect(parseAssetCode('AS-000012'), 12);
      expect(parseAssetCode('as12'), 12);
    });

    test('Abnormal: other text is not an asset', () {
      expect(assetIdFromQr('https://example.com/hello'), isNull);
      expect(parseAssetCode('room 502'), isNull);
    });

    test('Boundary: AS-000000 is not a valid id', () {
      expect(parseAssetCode('AS-000000'), isNull);
      expect(parseAssetCode('AS-000001'), 1);
    });
  });

  group('amounts', () {
    test('Normal: digits are grouped by three', () => expect(Fmt.groupDigits('1500000'), '1 500 000'));
    test('Abnormal: letters are dropped', () => expect(Fmt.groupDigits('12a3'), '123'));
    test('Boundary: at most 10 digits', () {
      expect(Fmt.isAmount('9 999 999 999'), isTrue);
      expect(Fmt.isAmount('10 000 000 000'), isFalse);
    });
  });
}
