import 'package:animations/animations.dart';
import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

import '../shared/app_icons.dart';

/*
 * Design tokens, copied from the web (frontend/src/index.css, "Bản vẽ" palette 16/11) so both apps look like one
 * product. Layout follows iOS conventions (docs in mobile/README.md): large titles, grouped inset lists, bottom sheets,
 * a bottom tab bar. Rules kept from the web: one primary button per screen, the blue → cyan gradient only on that
 * button, status = soft pill with a dot, orange only for what is overdue / failed.
 */

@immutable
class AppColors extends ThemeExtension<AppColors> {
  const AppColors({
    required this.frame,
    required this.surface,
    required this.raised,
    required this.border,
    required this.rule,
    required this.ink,
    required this.muted,
    required this.faint,
    required this.accent,
    required this.accentSoft,
    required this.accentInk,
    required this.positive,
    required this.negative,
    required this.warning,
    required this.brandFrom,
    required this.brandTo,
    required this.onBrand,
    required this.pills,
    required this.bar,
    required this.barIdle,
    required this.badge,
    required this.badgeInk,
    required this.hero,
    required this.heroInk,
    required this.heroMuted,
    required this.heroLine,
    required this.categories,
  });

  /// Page background behind the grouped cards (the web's "frame").
  final Color frame;

  /// Cards, sheets, the tab bar.
  final Color surface;

  /// Inputs, skeleton bars, pressed rows.
  final Color raised;
  final Color border;
  final Color rule;
  final Color ink;
  final Color muted;
  final Color faint;
  final Color accent;
  final Color accentSoft;
  final Color accentInk;
  final Color positive;
  final Color negative;
  final Color warning;
  final Color brandFrom;
  final Color brandTo;
  final Color onBrand;
  final Map<Tone, ({Color bg, Color ink})> pills;

  /// The floating tab bar (A+ 01/12, from direction B): navy pill and idle icons; the active capsule is
  /// [surface] with [ink] text.
  final Color bar;
  final Color barIdle;

  /// The count on a tab (new alerts / new jobs): cyan dot with navy figures.
  final Color badge;
  final Color badgeInk;

  /// The dark block on top of the sign-in screen: navy ground, blueprint grid lines, cyan glow.
  final Color hero;
  final Color heroInk;
  final Color heroMuted;
  final Color heroLine;

  /// Soft tint + icon colour per fault group (A+ 01/12): air con blue, water cyan, electrical yellow, the rest grey.
  final Map<FaultGroup, ({Color bg, Color ink})> categories;

  LinearGradient get brand => LinearGradient(colors: [brandFrom, brandTo]);

  /// A large-title bar over the fixed navy band: see-through at rest, navy once content scrolls under it.
  WidgetStateColor get heroBar =>
      WidgetStateColor.resolveWith((s) => s.contains(WidgetState.scrolledUnder) ? hero : hero.withValues(alpha: 0));

  static const light = AppColors(
    frame: Color(0xFFF0F3F8),
    surface: Color(0xFFFFFFFF),
    raised: Color(0xFFF5F7FB),
    border: Color(0xFFE1E6EE),
    rule: Color(0xFFEBEFF5),
    ink: Color(0xFF0F1F3D),
    muted: Color(0xFF56627A),
    faint: Color(0xFF5F6B82),
    accent: Color(0xFF2F6FED),
    accentSoft: Color(0xFFE3ECFD),
    accentInk: Color(0xFF1C4FC4),
    positive: Color(0xFF15803D),
    negative: Color(0xFFD1361B),
    warning: Color(0xFF92600A),
    brandFrom: Color(0xFF2F6FED),
    brandTo: Color(0xFF2CC6EA),
    onBrand: Color(0xFFFFFFFF),
    pills: {
      Tone.positive: (bg: Color(0xFFDCF5E6), ink: Color(0xFF0F5132)),
      Tone.negative: (bg: Color(0xFFFDE4DF), ink: Color(0xFF8F2410)),
      Tone.warning: (bg: Color(0xFFFBF0D6), ink: Color(0xFF6B4500)),
      Tone.neutral: (bg: Color(0xFFEDF1F7), ink: Color(0xFF39465C)),
      Tone.accent: (bg: Color(0xFFE3ECFD), ink: Color(0xFF173F9E)),
    },
    bar: Color(0xFF0B1830),
    barIdle: Color(0xFF8EA3C8),
    badge: Color(0xFF2CC6EA),
    badgeInk: Color(0xFF0B1830),
    hero: Color(0xFF0B1830),
    heroInk: Color(0xFFF2F6FD),
    heroMuted: Color(0xFF9FB2D3),
    heroLine: Color(0x1478AAFF),
    categories: {
      FaultGroup.airCon: (bg: Color(0xFFE3ECFD), ink: Color(0xFF2F6FED)),
      FaultGroup.water: (bg: Color(0xFFD7F4FA), ink: Color(0xFF0E7C93)),
      FaultGroup.electrical: (bg: Color(0xFFFEF3C7), ink: Color(0xFFA16207)),
      FaultGroup.other: (bg: Color(0xFFEDF1F7), ink: Color(0xFF39465C)),
    },
  );

  static const dark = AppColors(
    frame: Color(0xFF050B1E),
    surface: Color(0xFF0D1730),
    raised: Color(0xFF122042),
    border: Color(0xFF1E2D52),
    rule: Color(0xFF18254A),
    ink: Color(0xFFF2F6FD),
    muted: Color(0xFFB4C1D8),
    faint: Color(0xFF98A7C2),
    accent: Color(0xFF5AA2FF),
    accentSoft: Color(0xFF14284F),
    accentInk: Color(0xFFA6D0FF),
    positive: Color(0xFF3FCF7F),
    negative: Color(0xFFFF6B4F),
    warning: Color(0xFFF0B44C),
    brandFrom: Color(0xFF5AA2FF),
    brandTo: Color(0xFF38D3F2),
    onBrand: Color(0xFF05101F),
    pills: {
      Tone.positive: (bg: Color(0xFF133624), ink: Color(0xFF8FF0B5)),
      Tone.negative: (bg: Color(0xFF44201B), ink: Color(0xFFFFB4A5)),
      Tone.warning: (bg: Color(0xFF3A2D13), ink: Color(0xFFF6D58E)),
      Tone.neutral: (bg: Color(0xFF16264D), ink: Color(0xFFC9D2E1)),
      Tone.accent: (bg: Color(0xFF14284F), ink: Color(0xFFB5D0FF)),
    },
    bar: Color(0xFF1A2A52),
    barIdle: Color(0xFF93A6CB),
    badge: Color(0xFF38D3F2),
    badgeInk: Color(0xFF05101F),
    hero: Color(0xFF0F1E42),
    heroInk: Color(0xFFF2F6FD),
    heroMuted: Color(0xFF9FB2D3),
    heroLine: Color(0x1478AAFF),
    categories: {
      FaultGroup.airCon: (bg: Color(0xFF14284F), ink: Color(0xFF8DBBFF)),
      FaultGroup.water: (bg: Color(0xFF0E3340), ink: Color(0xFF6FDCF0)),
      FaultGroup.electrical: (bg: Color(0xFF3A2F12), ink: Color(0xFFF2CB63)),
      FaultGroup.other: (bg: Color(0xFF16264D), ink: Color(0xFFC9D2E1)),
    },
  );

  @override
  AppColors copyWith() => this;

  @override
  AppColors lerp(AppColors? other, double t) => t < 0.5 ? this : (other ?? this);
}

/// The five pill tones of the web's Badge.
enum Tone { positive, negative, warning, neutral, accent }

/// Colour families for fault groups (case_categories.group_name). Only three get their own colour so screens stay
/// calm; every other group (Elevator, Doors and locks, Ceiling and walls, Fire safety, …) is grey.
enum FaultGroup { airCon, water, electrical, other }

/// Motion tokens (A+ 01/12, rule M9): short and calm. Skipped when the phone asks for less motion.
abstract final class Motion {
  static const fast = Duration(milliseconds: 150);
  static const medium = Duration(milliseconds: 250);
  static const slow = Duration(milliseconds: 400);

  /// Gap between items that come in one after another (stagger).
  static const step = Duration(milliseconds: 40);
  static const curve = Curves.easeOutCubic;

  /// true when the phone's "remove animations" setting is on.
  static bool off(BuildContext context) => MediaQuery.disableAnimationsOf(context);
}

/// Spacing scale (4-pt grid) and radii. Touch targets are at least 48 dp (Android) — iOS asks 44 pt.
abstract final class Space {
  static const xs = 4.0;
  static const s = 8.0;
  static const m = 12.0;
  static const l = 16.0;
  static const xl = 24.0;
  static const xxl = 32.0;
  static const gutter = 16.0;
  static const minTouch = 48.0;

  /// Room under the content of a tab screen for the floating tab bar (64 tall, 18 above the edge, some air).
  static const tabBarClearance = 104.0;
}

abstract final class Radii {
  static const card = 14.0;
  static const control = 12.0;
  static const sheet = 20.0;
  static const hero = 28.0;
  static const pill = 999.0;
}

extension AppThemeContext on BuildContext {
  AppColors get colors => Theme.of(this).extension<AppColors>()!;
  TextTheme get text => Theme.of(this).textTheme;
}

/// The bundled font family (assets/fonts, declared in pubspec.yaml): Be Vietnam Pro, like the web.
const _font = 'BeVietnamPro';

ThemeData buildTheme(Brightness brightness) {
  final c = brightness == Brightness.light ? AppColors.light : AppColors.dark;
  final scheme = ColorScheme.fromSeed(
    seedColor: c.accent,
    brightness: brightness,
    primary: c.accent,
    onPrimary: c.onBrand,
    surface: c.surface,
    onSurface: c.ink,
    error: c.negative,
  );

  // iOS-like type ramp, a step smaller for Android density: large title 30, title 20, headline 17, body 16,
  // subhead 15, footnote 13, caption 12. No light weights below 17 (HIG).
  TextStyle s(double size, FontWeight w, {double? height, Color? color, double spacing = 0}) => TextStyle(
        fontFamily: _font,
        fontSize: size,
        fontWeight: w,
        height: height,
        letterSpacing: spacing,
        color: color ?? c.ink,
      );
  final text = TextTheme(
    displaySmall: s(30, FontWeight.w700, height: 1.15, spacing: -0.5),
    // The expanded large title of SliverAppBar.large (iOS large title).
    headlineMedium: s(30, FontWeight.w700, height: 1.15, spacing: -0.5),
    titleLarge: s(20, FontWeight.w700, height: 1.25, spacing: -0.2),
    titleMedium: s(17, FontWeight.w600, height: 1.3),
    titleSmall: s(15, FontWeight.w600, height: 1.3),
    bodyLarge: s(16, FontWeight.w400, height: 1.4),
    bodyMedium: s(15, FontWeight.w400, height: 1.4),
    bodySmall: s(13, FontWeight.w400, height: 1.35, color: c.muted),
    labelLarge: s(16, FontWeight.w600),
    labelMedium: s(13, FontWeight.w600, color: c.muted),
    labelSmall: s(12, FontWeight.w500, color: c.muted),
  );

  OutlineInputBorder border(Color color, [double width = 1]) => OutlineInputBorder(
        borderRadius: BorderRadius.circular(Radii.control),
        borderSide: BorderSide(color: color, width: width),
      );

  return ThemeData(
    useMaterial3: true,
    brightness: brightness,
    colorScheme: scheme,
    fontFamily: _font,
    scaffoldBackgroundColor: c.frame,
    textTheme: text,
    extensions: [c],
    splashFactory: InkSparkle.splashFactory,
    iconTheme: IconThemeData(color: c.ink, size: 22),
    // The automatic back / close buttons of app bars use the Hugeicons set too.
    actionIconTheme: ActionIconThemeData(
      backButtonIconBuilder: (_) => const AppIcon(AppIcons.back),
      closeButtonIconBuilder: (_) => const AppIcon(AppIcons.close),
    ),
    // A pushed screen (a case, the request form, the scanner) grows out of the one below (package animations,
    // BSD-3, approved 01/12). Every platform the same, so the web build used for checks looks like the phone.
    pageTransitionsTheme: PageTransitionsTheme(
      builders: {
        for (final p in TargetPlatform.values)
          p: SharedAxisPageTransitionsBuilder(transitionType: SharedAxisTransitionType.scaled, fillColor: c.frame),
      },
    ),
    // Direction 3 "header band" (Leader 01/12): every screen opens on navy, so app bars are navy with white text
    // and the status bar icons are light in both themes.
    appBarTheme: AppBarTheme(
      backgroundColor: c.hero,
      surfaceTintColor: Colors.transparent,
      foregroundColor: c.heroInk,
      elevation: 0,
      scrolledUnderElevation: 0,
      centerTitle: true,
      systemOverlayStyle: SystemUiOverlayStyle.light,
    ),
    dividerTheme: DividerThemeData(color: c.rule, thickness: 1, space: 1),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: c.raised,
      contentPadding: const EdgeInsets.symmetric(horizontal: 14, vertical: 14),
      border: border(c.border),
      enabledBorder: border(c.border),
      focusedBorder: border(c.accent, 2),
      errorBorder: border(c.negative),
      focusedErrorBorder: border(c.negative, 2),
      labelStyle: text.bodyMedium?.copyWith(color: c.muted),
      floatingLabelStyle: text.bodyMedium?.copyWith(color: c.accent),
      hintStyle: text.bodyMedium?.copyWith(color: c.faint),
      helperStyle: text.bodySmall,
      errorStyle: text.bodySmall?.copyWith(color: c.negative),
      helperMaxLines: 3,
      errorMaxLines: 3,
    ),
    navigationBarTheme: NavigationBarThemeData(
      backgroundColor: c.surface,
      surfaceTintColor: Colors.transparent,
      indicatorColor: c.accentSoft,
      height: 64,
      labelTextStyle: WidgetStateProperty.resolveWith(
        (states) => text.labelSmall?.copyWith(
          color: states.contains(WidgetState.selected) ? c.accentInk : c.muted,
          fontWeight: states.contains(WidgetState.selected) ? FontWeight.w600 : FontWeight.w500,
        ),
      ),
      iconTheme: WidgetStateProperty.resolveWith(
        (states) => IconThemeData(color: states.contains(WidgetState.selected) ? c.accentInk : c.muted, size: 24),
      ),
    ),
    bottomSheetTheme: BottomSheetThemeData(
      backgroundColor: c.surface,
      surfaceTintColor: Colors.transparent,
      showDragHandle: true,
      dragHandleColor: c.border,
      shape: const RoundedRectangleBorder(borderRadius: BorderRadius.vertical(top: Radius.circular(Radii.sheet))),
    ),
    dialogTheme: DialogThemeData(
      backgroundColor: c.surface,
      surfaceTintColor: Colors.transparent,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(Radii.sheet)),
    ),
    snackBarTheme: SnackBarThemeData(
      behavior: SnackBarBehavior.floating,
      backgroundColor: c.ink,
      contentTextStyle: text.bodyMedium?.copyWith(color: c.surface),
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(Radii.control)),
    ),
    segmentedButtonTheme: SegmentedButtonThemeData(
      style: ButtonStyle(
        visualDensity: VisualDensity.standard,
        side: WidgetStatePropertyAll(BorderSide(color: c.border)),
        backgroundColor: WidgetStateProperty.resolveWith(
          (s) => s.contains(WidgetState.selected) ? c.surface : c.raised,
        ),
        foregroundColor: WidgetStateProperty.resolveWith(
          (s) => s.contains(WidgetState.selected) ? c.ink : c.muted,
        ),
        textStyle: WidgetStatePropertyAll(text.labelMedium),
      ),
    ),
    textButtonTheme: TextButtonThemeData(
      style: TextButton.styleFrom(
        foregroundColor: c.accent,
        minimumSize: const Size(Space.minTouch, Space.minTouch),
        textStyle: text.labelLarge,
      ),
    ),
    outlinedButtonTheme: OutlinedButtonThemeData(
      style: OutlinedButton.styleFrom(
        foregroundColor: c.ink,
        minimumSize: const Size(Space.minTouch, 50),
        side: BorderSide(color: c.border),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(Radii.control)),
        textStyle: text.labelLarge,
      ),
    ),
    progressIndicatorTheme: ProgressIndicatorThemeData(color: c.accent, linearTrackColor: c.raised),
    checkboxTheme: CheckboxThemeData(
      fillColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? c.accent : null),
    ),
    radioTheme: RadioThemeData(
      fillColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? c.accent : c.muted),
    ),
    switchTheme: SwitchThemeData(
      trackColor: WidgetStateProperty.resolveWith((s) => s.contains(WidgetState.selected) ? c.accent : null),
    ),
  );
}
