import 'package:intl/intl.dart';

/// Date, time and money in the same words as the web (shared/utils/format.ts). Times show in the phone's local zone.
abstract final class Fmt {
  static final _dateTime = DateFormat('d MMM yyyy, HH:mm', 'en_GB');
  static final _date = DateFormat('d MMM yyyy', 'en_GB');
  static final _shortDate = DateFormat('EEE d MMM', 'en_GB');
  static final _time = DateFormat('HH:mm', 'en_GB');
  static final _vnd = NumberFormat.decimalPattern('vi_VN');

  static DateTime? parse(String? iso) => iso == null ? null : DateTime.tryParse(iso)?.toLocal();

  static String dateTime(String? iso) {
    final d = parse(iso);
    return d == null ? '—' : _dateTime.format(d);
  }

  static String date(String? iso) {
    final d = parse(iso);
    return d == null ? '—' : _date.format(d);
  }

  static String shortDate(DateTime d) => _shortDate.format(d);

  static String time(String? iso) {
    final d = parse(iso);
    return d == null ? '—' : _time.format(d);
  }

  /// "3 h 10 m", "2 d 4 h", "45 m".
  static String duration(Duration d) {
    final abs = d.abs();
    if (abs.inDays >= 1) return '${abs.inDays} d ${abs.inHours % 24} h';
    if (abs.inHours >= 1) return '${abs.inHours} h ${abs.inMinutes % 60} m';
    return '${abs.inMinutes} m';
  }

  /// "Just now", "3 h 10 m ago", "Yesterday", "4 d ago", then the date.
  static String relative(String? iso, [DateTime? now]) {
    final d = parse(iso);
    if (d == null) return '—';
    final diff = (now ?? DateTime.now()).difference(d);
    if (diff.inMinutes < 1) return 'Just now';
    if (diff.inDays < 1) return '${duration(diff)} ago';
    if (diff.inDays < 2) return 'Yesterday';
    if (diff.inDays < 7) return '${diff.inDays} d ago';
    return _date.format(d);
  }

  /// "1.500.000 VND" (Vietnamese grouping).
  static String vnd(num amount) => '${_vnd.format(amount)} VND';

  /// Meeting note 18/11: an amount is typed with a space every three digits ("1 500 000").
  static String groupDigits(String value) {
    final digits = value.replaceAll(RegExp(r'\D'), '').replaceFirst(RegExp(r'^0+(?=\d)'), '');
    final cut = digits.length > 10 ? digits.substring(0, 10) : digits;
    return cut.replaceAllMapped(RegExp(r'\B(?=(\d{3})+(?!\d))'), (_) => ' ');
  }

  static int amountOf(String value) => int.tryParse(value.replaceAll(' ', '')) ?? 0;

  static bool isAmount(String value) => RegExp(r'^\d{1,10}$').hasMatch(value.replaceAll(' ', ''));
}
