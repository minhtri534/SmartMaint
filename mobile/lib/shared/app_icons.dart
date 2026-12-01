import 'package:flutter/material.dart';
import 'package:hugeicons/hugeicons.dart';

import '../app/theme.dart';

/*
 * Icons (A+ 01/12): Hugeicons free set, stroke-rounded (package hugeicons, MIT, approved by the Leader 01/12).
 * Screens use these names, never HugeIcons.* or Material Icons.* directly, so a swap stays in one file.
 * Exception: the filled star of a rating (the free set has no filled style).
 */

/// One Hugeicons glyph (the package stores an icon as SVG elements).
typedef Glyph = List<List<dynamic>>;

abstract final class AppIcons {
  // Tabs
  static const Glyph home = HugeIcons.strokeRoundedHome01;
  static const Glyph today = HugeIcons.strokeRoundedCalendar03;
  static const Glyph requests = HugeIcons.strokeRoundedTask01;
  static const Glyph jobs = HugeIcons.strokeRoundedWrench01;
  static const Glyph assistant = HugeIcons.strokeRoundedBubbleChat;
  static const Glyph alerts = HugeIcons.strokeRoundedNotification01;
  static const Glyph account = HugeIcons.strokeRoundedUserCircle;

  // Actions
  static const Glyph add = HugeIcons.strokeRoundedAdd01;
  static const Glyph scan = HugeIcons.strokeRoundedQrCode;
  static const Glyph back = HugeIcons.strokeRoundedArrowLeft01;
  static const Glyph next = HugeIcons.strokeRoundedArrowRight01;
  static const Glyph forward = HugeIcons.strokeRoundedArrowRight02;
  static const Glyph expand = HugeIcons.strokeRoundedArrowDown01;
  static const Glyph send = HugeIcons.strokeRoundedArrowUp02;
  static const Glyph close = HugeIcons.strokeRoundedCancel01;
  static const Glyph more = HugeIcons.strokeRoundedMoreHorizontal;
  static const Glyph search = HugeIcons.strokeRoundedSearch01;
  static const Glyph edit = HugeIcons.strokeRoundedPencilEdit02;
  static const Glyph remove = HugeIcons.strokeRoundedRemove01;
  static const Glyph play = HugeIcons.strokeRoundedPlay;
  static const Glyph pause = HugeIcons.strokeRoundedPause;
  static const Glyph signOut = HugeIcons.strokeRoundedLogout03;
  static const Glyph camera = HugeIcons.strokeRoundedCamera01;
  static const Glyph gallery = HugeIcons.strokeRoundedImage02;
  static const Glyph addPhoto = HugeIcons.strokeRoundedImageAdd01;
  static const Glyph brokenImage = HugeIcons.strokeRoundedImageNotFound01;
  static const Glyph torch = HugeIcons.strokeRoundedFlashlight;
  static const Glyph show = HugeIcons.strokeRoundedView;
  static const Glyph hide = HugeIcons.strokeRoundedViewOff;
  static const Glyph handshake = HugeIcons.strokeRoundedAgreement01;
  static const Glyph spark = HugeIcons.strokeRoundedSparkles;

  // States
  static const Glyph check = HugeIcons.strokeRoundedTick02;
  static const Glyph checkCircle = HugeIcons.strokeRoundedCheckmarkCircle02;
  static const Glyph cross = HugeIcons.strokeRoundedCancel01;
  static const Glyph crossCircle = HugeIcons.strokeRoundedCancelCircle;
  static const Glyph notApplicable = HugeIcons.strokeRoundedMinusSignCircle;
  static const Glyph info = HugeIcons.strokeRoundedInformationCircle;
  static const Glyph warning = HugeIcons.strokeRoundedAlert02;
  static const Glyph error = HugeIcons.strokeRoundedAlertCircle;
  static const Glyph clock = HugeIcons.strokeRoundedClock01;
  static const Glyph calendar = HugeIcons.strokeRoundedCalendar03;
  static const Glyph star = HugeIcons.strokeRoundedStar;
  static const Glyph done = HugeIcons.strokeRoundedTaskDaily01;
  static const Glyph place = HugeIcons.strokeRoundedLocation01;
  static const Glyph building = HugeIcons.strokeRoundedBuilding03;
  static const Glyph mail = HugeIcons.strokeRoundedMail01;
  static const Glyph lock = HugeIcons.strokeRoundedSquareLock02;
  static const Glyph planned = HugeIcons.strokeRoundedCalendarCheckIn01;

  // Fault groups (see [faultGroupOf])
  static const Glyph airCon = HugeIcons.strokeRoundedSnow;
  static const Glyph water = HugeIcons.strokeRoundedDroplet;
  static const Glyph electrical = HugeIcons.strokeRoundedFlash;
  static const Glyph elevator = HugeIcons.strokeRoundedArrowUpDown;
  static const Glyph door = HugeIcons.strokeRoundedDoorLock;
  static const Glyph wall = HugeIcons.strokeRoundedBrickWall;
  static const Glyph fire = HugeIcons.strokeRoundedFireExtinguisher;
  static const Glyph repair = HugeIcons.strokeRoundedWrench01;
}

/// An icon from [AppIcons]. Colour and size come from the surrounding [IconTheme] unless given.
class AppIcon extends StatelessWidget {
  const AppIcon(this.glyph, {super.key, this.size, this.color, this.strokeWidth = 1.8, this.semanticLabel});

  final Glyph glyph;
  final double? size;
  final Color? color;
  final double strokeWidth;

  /// Only for an icon that carries meaning alone (no text next to it).
  final String? semanticLabel;

  @override
  Widget build(BuildContext context) {
    final icon = HugeIcon(
      icon: glyph,
      size: size ?? IconTheme.of(context).size ?? 24,
      color: color,
      strokeWidth: strokeWidth,
    );
    return semanticLabel == null ? ExcludeSemantics(child: icon) : Semantics(label: semanticLabel, child: icon);
  }
}

/// The fault group of a case from its fault category ("Air conditioning · Not cooling" → air con).
/// The group names come from case_categories.group_name (database/Data.sql).
FaultGroup faultGroupOf(String serviceTypeName) {
  final group = serviceTypeName.split(' · ').first.trim().toLowerCase();
  if (group.isEmpty) return FaultGroup.other;
  if (group.contains('air') || group.contains('hvac') || group.contains('ventilat')) return FaultGroup.airCon;
  if (group.contains('water') || group.contains('plumb')) return FaultGroup.water;
  if (group.contains('electric') || group.contains('light') || group.contains('power')) return FaultGroup.electrical;
  return FaultGroup.other;
}

/// The icon of a fault group; the grey groups still get their own picture.
Glyph faultGlyphOf(String serviceTypeName) {
  final group = serviceTypeName.split(' · ').first.trim().toLowerCase();
  return switch (faultGroupOf(serviceTypeName)) {
    FaultGroup.airCon => AppIcons.airCon,
    FaultGroup.water => AppIcons.water,
    FaultGroup.electrical => AppIcons.electrical,
    FaultGroup.other when group.contains('elevator') || group.contains('lift') => AppIcons.elevator,
    FaultGroup.other when group.contains('door') || group.contains('lock') => AppIcons.door,
    FaultGroup.other when group.contains('ceiling') || group.contains('wall') => AppIcons.wall,
    FaultGroup.other when group.contains('fire') => AppIcons.fire,
    FaultGroup.other => AppIcons.repair,
  };
}

/// The tinted square with the fault group's icon at the start of a case row (A+ "icon chip").
class FaultIcon extends StatelessWidget {
  const FaultIcon(this.serviceTypeName, {super.key, this.size = 38, this.planned = false});

  final String serviceTypeName;
  final double size;

  /// A planned-maintenance case shows a calendar instead (it has no fault).
  final bool planned;

  @override
  Widget build(BuildContext context) {
    final c = context.colors;
    final tint = planned ? (bg: c.accentSoft, ink: c.accent) : c.categories[faultGroupOf(serviceTypeName)]!;
    return Container(
      width: size,
      height: size,
      decoration: BoxDecoration(color: tint.bg, borderRadius: BorderRadius.circular(size * 0.32)),
      alignment: Alignment.center,
      child: AppIcon(planned ? AppIcons.planned : faultGlyphOf(serviceTypeName), size: size * 0.55, color: tint.ink),
    );
  }
}
