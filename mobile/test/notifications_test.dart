import 'package:flutter_test/flutter_test.dart';
import 'package:smartmaint_mobile/features/cases/case_models.dart';
import 'package:smartmaint_mobile/features/notifications/notifications.dart';

/// BM02 SR-18: the app opens the case the API names, and knows only the API's hold reasons.
void main() {
  Map<String, dynamic> note({Object? caseId}) =>
      {'id': 7, 'details': 'Change list AC-000003 "Floor 2" needs your approval.', 'sentAt': '2026-12-04T03:00:00Z', 'caseId': caseId};

  test('Normal: the case to open comes from caseId', () {
    expect(AppNotification.fromJson(note(caseId: 12)).caseId, 12);
  });

  test('Abnormal: a case code in the text without caseId opens nothing', () {
    final n = AppNotification.fromJson({...note(), 'details': 'CS-000012 was approved.'});
    expect(n.caseId, isNull);
  });

  test('Boundary: a hold reason the API dropped is read as no reason', () {
    expect(HoldReason.parse('waiting_parts'), isNull);
    expect(HoldReason.parse('waiting_third_party'), HoldReason.waitingThirdParty);
  });
}
