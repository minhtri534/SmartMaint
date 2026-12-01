import 'package:flutter_test/flutter_test.dart';
import 'package:smartmaint_mobile/app/theme.dart';
import 'package:smartmaint_mobile/features/cases/case_models.dart';
import 'package:smartmaint_mobile/features/home/home_figures.dart';
import 'package:smartmaint_mobile/shared/app_icons.dart';
import 'package:smartmaint_mobile/shared/slide_action.dart';

import 'cases_test.dart' show row;

/// A case with an id and the fields the A+ home figures read (01/12).
CaseSummary caseOf(
  int id, {
  String status = 'in_progress',
  String submittedAt = '2026-11-20T01:00:00Z',
  String? completedAt,
  String? plannedStartAt,
}) =>
    CaseSummary.fromJson({
      ...row(status: status, completedAt: completedAt),
      'id': id,
      'submittedAt': submittedAt,
      'plannedStartAt': plannedStartAt,
    });

void main() {
  group('pickNowCase (customer home card)', () {
    test('Normal: the request being fixed wins over a newer one that waits for review', () {
      final now = pickNowCase([
        caseOf(1, status: 'pending', submittedAt: '2026-11-25T01:00:00Z'),
        caseOf(2, status: 'in_progress', submittedAt: '2026-11-20T01:00:00Z'),
      ]);
      expect(now?.id, 2);
    });

    test('Abnormal: only closed or cancelled requests → nothing to show', () {
      expect(pickNowCase([caseOf(1, status: 'closed'), caseOf(2, status: 'cancelled')]), isNull);
      expect(pickNowCase(const []), isNull);
    });

    test('Boundary: two requests at the same step → the newest one', () {
      final now = pickNowCase([
        caseOf(1, status: 'accepted', submittedAt: '2026-11-20T01:00:00Z'),
        caseOf(2, status: 'approved', submittedAt: '2026-11-21T01:00:00Z'),
      ]);
      expect(now?.id, 2);
    });
  });

  group('averageFixDays (customer home figure)', () {
    test('Normal: average of the fixed requests, in days', () {
      final avg = averageFixDays([
        caseOf(1, status: 'closed', submittedAt: '2026-11-20T00:00:00Z', completedAt: '2026-11-21T00:00:00Z'),
        caseOf(2, status: 'completed', submittedAt: '2026-11-20T00:00:00Z', completedAt: '2026-11-23T00:00:00Z'),
        caseOf(3, status: 'in_progress'),
      ]);
      expect(avg, closeTo(2.0, 0.001));
    });

    test('Abnormal: a fix dated before the report is skipped, nothing usable → null', () {
      expect(
        averageFixDays([caseOf(1, status: 'closed', submittedAt: '2026-11-22T00:00:00Z', completedAt: '2026-11-21T00:00:00Z')]),
        isNull,
      );
    });

    test('Boundary: fixed in the same minute counts as 0 days', () {
      expect(
        averageFixDays([caseOf(1, status: 'closed', submittedAt: '2026-11-22T08:00:00Z', completedAt: '2026-11-22T08:00:30Z')]),
        0,
      );
    });
  });

  group('pickNextJob (technician home card)', () {
    test('Normal: the accepted job planned soonest', () {
      final next = pickNextJob([
        caseOf(1, status: 'accepted', plannedStartAt: '2026-12-02T07:00:00Z'),
        caseOf(2, status: 'accepted', plannedStartAt: '2026-12-01T07:30:00Z'),
      ]);
      expect(next?.id, 2);
    });

    test('Abnormal: jobs already started or still to answer are not "next"', () {
      expect(pickNextJob([caseOf(1, status: 'in_progress'), caseOf(2, status: 'approved')]), isNull);
    });

    test('Boundary: a job without a planned start comes after the planned ones', () {
      final next = pickNextJob([
        caseOf(1, status: 'accepted'),
        caseOf(2, status: 'accepted', plannedStartAt: '2026-12-09T07:00:00Z'),
      ]);
      expect(next?.id, 2);
    });
  });

  group('faultGroupOf (icon colour per fault group)', () {
    test('Normal: the seed groups get their colour family', () {
      expect(faultGroupOf('Air conditioning · Not cooling'), FaultGroup.airCon);
      expect(faultGroupOf('Water · Clogged drain'), FaultGroup.water);
      expect(faultGroupOf('Electrical · Light not working'), FaultGroup.electrical);
    });

    test('Abnormal: an unknown or empty group is grey', () {
      expect(faultGroupOf('Fire safety · False fire alarm'), FaultGroup.other);
      expect(faultGroupOf(''), FaultGroup.other);
    });

    test('Boundary: a name without " · " is read as the group itself', () {
      expect(faultGroupOf('Air conditioning'), FaultGroup.airCon);
      expect(faultGlyphOf('Elevator'), AppIcons.elevator);
    });
  });

  group('initialsOf', () {
    test('Normal: first and last word', () => expect(initialsOf('Hoang Van Nam'), 'HN'));
    test('Abnormal: blank name → "?"', () => expect(initialsOf('   '), '?'));
    test('Boundary: one short word', () => expect(initialsOf('a'), 'A'));
  });

  group('slideReached (slide to start)', () {
    test('Normal: past 80 % of the track fires', () => expect(slideReached(90, 100), isTrue));
    test('Abnormal: no track (0 wide) never fires', () => expect(slideReached(10, 0), isFalse));
    test('Boundary: exactly 80 % fires, just under does not', () {
      expect(slideReached(80, 100), isTrue);
      expect(slideReached(79.9, 100), isFalse);
    });
  });
}
