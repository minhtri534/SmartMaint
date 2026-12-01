import 'case_models.dart';

/*
 * Fallback for the AI suggestion (F3 section 4, point 1), same rules as the web's features/cases/suggest.ts: used when
 * the API says the AI is not available, so the button still helps. It matches keywords; the customer decides.
 */

final _rules = <(RegExp, String)>[
  (RegExp(r'(burst|flood|ngập|vỡ ống)'), 'Water · Burst pipe or flooding'),
  (
    RegExp(r'(stuck|trapped|kẹt).*(elevator|lift|thang)|(elevator|lift|thang).*(stuck|kẹt)'),
    'Elevator · Person stuck in elevator',
  ),
  (RegExp(r'(elevator|lift|thang máy)'), 'Elevator · Elevator out of service'),
  (
    RegExp(r'(air ?con|\bac\b|điều hòa|máy lạnh).*(drip|water|nước)|(drip|water).*(air ?con|\bac\b)'),
    'Air conditioning · Water dripping from unit',
  ),
  (RegExp(r'(air ?con|\bac\b|điều hòa|máy lạnh|cooling|warm air|không mát)'), 'Air conditioning · Not cooling'),
  (RegExp(r'(leak|drip|rò|rỉ)'), 'Water · Leaking pipe or tap'),
  (RegExp(r'(clog|drain|tắc|nghẹt)'), 'Water · Clogged drain'),
  (RegExp(r'(toilet|flush|bồn cầu)'), 'Water · Toilet not flushing'),
  (RegExp(r'(breaker|trip|aptomat|cb nhảy)'), 'Electrical · Breaker keeps tripping'),
  (RegExp(r'(socket|outlet|switch|ổ cắm|công tắc)'), 'Electrical · Socket or switch not working'),
  (RegExp(r'(no power|power outage|mất điện)'), 'Electrical · Power outage in one area'),
  (RegExp(r'(light|lamp|bulb|flicker|đèn)'), 'Electrical · Light not working'),
  (RegExp(r'(door|lock|latch|cửa|khóa)'), 'Doors and locks · Door or lock broken'),
  (RegExp(r'(stain|ceiling|trần|thấm)'), 'Ceiling and walls · Water stain on ceiling'),
  (RegExp(r'(fire alarm|smoke alarm|báo cháy)'), 'Fire safety · False fire alarm'),
];

RequestSuggestion suggestByRules(String description, List<ServiceType> types) {
  final text = description.toLowerCase();
  int? match;
  for (final (pattern, name) in _rules) {
    if (pattern.hasMatch(text)) {
      match = types.where((t) => t.fullName == name).firstOrNull?.id;
      break;
    }
  }
  final tips = <String>[
    if (text.length < 40) 'Add more detail: what exactly happens, and since when?',
    if (!RegExp(r'(desk|stall|unit|left|right|near|next to|corner|room|floor|bàn|góc|cạnh)').hasMatch(text))
      'Say exactly where it is (which desk, unit or stall) so the technician finds it fast.',
  ];
  return RequestSuggestion.rules(match, tips);
}
