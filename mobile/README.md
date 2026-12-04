# SmartMaint mobile (Flutter)

App Android cho **2 role: Customer và Technician** (dựng 26/11/2026). Làm đủ chức năng như web của 2 role này, gọi cùng API .NET, nhưng bố cục lại cho điện thoại. Manager / Staff / Admin vẫn dùng web; đăng nhập bằng 3 role đó thì app báo dùng website.

## Chạy

```powershell
cd mobile
flutter pub get
flutter run                                          # API live trên Railway (mặc định)
flutter run --dart-define=API_BASE_URL=http://10.0.2.2:5080   # API chạy trên máy, từ Android emulator
flutter test                                          # unit test (N / A / B)
flutter analyze
```

- `API_BASE_URL` mặc định là `https://api-production-8b407bf0.up.railway.app` (`lib/core/env.dart`). Điện thoại thật cùng Wi-Fi thì dùng IP LAN của máy chạy API.
- Tài khoản thử: các tài khoản seed trong `database/Data.sql` (customer@…, technician@…, duc@…); mật khẩu ghi ở đầu file đó.
- **Xem nhanh trên máy tính** (không có emulator): build bản web rồi mở ở cỡ điện thoại. Cổng 5173 vì CORS của API local chỉ mở cho cổng này. Entry `mobile-web` trong `.claude/launch.json` phục vụ thư mục build.
  ```powershell
  flutter build web --debug -o "$env:TEMP\smartmaint-mobile-web" --dart-define=API_BASE_URL=http://localhost:5080
  ```
  Ghi chú 26/11: trên máy Leader, `impellerc` của Flutter lúc được lúc không ghi được vào `mobile\build\…` (`flutter test` cũng có khi lỗi `ShaderCompilerException`, chạy lại là qua) (có thể do Windows chặn ghi trong thư mục Documents), nên phải build ra `%TEMP%`. Nếu `flutter build apk` gặp lỗi `ShaderCompilerException … Could not write file`, xem Windows Security › Controlled folder access.
- Android: máy còn thiếu `cmdline-tools` và chưa chấp nhận license (`flutter doctor --android-licenses`).

## Thư viện (Leader duyệt 26/11)

`flutter_riverpod` (state, giống TanStack Query bên web) · `go_router` (điều hướng) · `dio` (HTTP) · `flutter_secure_storage` (JWT) · `image_picker` (camera / thư viện ảnh) · `mobile_scanner` (quét QR) · `intl` (ngày giờ, VND) · `web_socket_channel` (realtime, gói chính thức của Dart, Leader duyệt 01/12); dev: `flutter_launcher_icons` (sinh icon app). Thêm gói khác phải hỏi Trí.

Thêm 01/12 cho giao diện A+ (Leader duyệt 01/12, không dùng `lottie`):

| Gói | Giấy phép | Dùng cho |
|---|---|---|
| `hugeicons` 4.x | MIT | Mọi icon, qua `shared/app_icons.dart` (bộ miễn phí chỉ có nét; sao đặc của đánh giá vẫn là Material) |
| `flutter_animate` 4.5 | BSD-3 | Chuyển động trong màn: `shared/motion.dart` (Enter, CountUp, quầng sáng) |
| `animations` 3.x | BSD-3 (đội Flutter) | Chuyển màn: SharedAxis (theme `pageTransitionsTheme`, các bước form gửi yêu cầu) |

## Cấu trúc (giống web: chia theo feature)

```
lib/
├── main.dart                 ProviderScope + MaterialApp.router
├── app/   theme.dart         token màu chép từ frontend/src/index.css, type ramp, spacing
│          router.dart        mọi màn hình, tab bar theo role, chuyển hướng theo đăng nhập
├── core/  api_client.dart    Dio duy nhất, gắn Bearer, lỗi luôn là ApiError (switch theo code)
│          env.dart, token_storage.dart, format.dart
├── shared/                   widget dùng chung: Section (danh sách nhóm), AppCard, Pill, InfoBanner, Loading/Error/EmptyBlock,
│                             PrimaryButton, LargeTitlePage / HeaderPage, showAppSheet, PickerField, PhotoField, ProductMark;
│                             app_icons (AppIcons, FaultIcon), floating_tab_bar, hero_band, motion, slide_action (A+ 01/12)
└── features/
    ├── auth/                 đăng nhập (e-mail hoặc SĐT), đổi mật khẩu (bắt buộc lần đầu)
    ├── cases/                case_models.dart (khớp DTO), cases_api.dart (1 hàm / endpoint + provider), sla.dart,
    │                         suggest.dart, pages/ (My requests, New request, Work orders, Case detail), widgets/
    ├── home/                 Customer Overview, Technician Today
    ├── notifications/        danh sách + số mới; cập nhật ngay qua socket realtime (01/12), không có push khi app đóng
    ├── assistant/            chat AI (/api/ai/chat)
    ├── qr/                   quét nhãn QR → form báo lỗi điền sẵn (customer) / thông tin thiết bị (technician)
    └── account/              thông tin tài khoản, đổi mật khẩu, đăng xuất
```

Quy tắc giữ như web: gọi API chỉ qua `*_api.dart`; **server quyết nút nào hiện** (`allowedActions`), app chỉ vẽ; nút không dùng được thì ẩn; lỗi form từ server gắn vào đúng field (`ApiError.field`).

## Màn hình theo role

| Tab | Customer | Technician |
|---|---|---|
| 1 | **Home** — nút Report a problem + QR, yêu cầu đi xa nhất dạng thẻ theo dõi 5 bước, yêu cầu khác đang mở, 2 số liệu, vừa đóng, loại lỗi hay gặp | **Today** — lịch 7 ngày (chạm ngày → sheet), việc kế tiếp có "trượt để bắt đầu", việc theo deadline |
| 2 | **Requests** — nút New request đầu trang, Open / Finished / All | **Jobs** — ô tìm, To do (chia "Needs your answer" / "In hand") / Done / Closed |
| 3 | Assistant | Assistant |
| 4 | Alerts | Alerts |
| 5 | Account | Account |

Mở từ các tab (che tab bar): chi tiết case `/cases/:id`, form báo lỗi `/requests/new` 3 bước (Asset → The problem → Urgency, photos; `?from=` = Submit again, `?roomId=&assetId=` = từ nhãn QR, hai trường hợp này vào thẳng bước 2), máy quét `/scan`, đổi mật khẩu.

Thao tác trên case (nút chính ghim ở đáy, các nút khác trong "…"):
- Customer: Rate the service · Still not fixed (7 ngày sau khi đóng) · Cancel (khi còn Pending) · Submit again (khi bị Reject).
- Technician: Accept / Decline → Start work (hoặc trượt ở thẻ Next của Today) → Put on hold / Continue → Mark completed (sheet tóm tắt task, giờ, chi phí) · Needs outside party (F5). Task: chạm task chưa làm → mở tại chỗ 3 nút Successful / Fail / N/A (Successful, N/A lưu ngay; Fail mở sheet đầy đủ vì phải ghi lỗi + ảnh) và link "Add a note or photos"; task đã làm → mở sheet để sửa. Checklist F2 bị Fail thì chọn sửa tại chỗ hay tạo case sửa (nguy hiểm → khẩn cấp F4). Giờ làm và chi phí (có số hoá đơn / ảnh hoá đơn) nằm trong mục Work.
- Chi tiết case: khách thấy mục **Progress** (các bước đã qua có giờ và người làm, bước đang làm nhấp nháy, các bước còn lại màu xám); kỹ thuật viên thấy **History** ở cuối. Bỏ hai tab Details / History cũ.

## Giao diện

Giữ **thương hiệu web** (màu "Bản vẽ", dải xanh dương → cyan chỉ cho nút chính, logo "Tầng lệch") với **bố cục kiểu iOS** (Leader chốt 26/11). **01/12: giao diện "A+"** — Leader chọn hướng A (sáng, gần web) và lấy từ hướng B tab bar nổi màu xanh đen + màn đăng nhập có khối tối, lưới bản vẽ, quầng sáng cyan. Mockup và nghiên cứu: https://claude.ai/artifact/C4vREqzKD4X848LhE4qhfQ (riêng tư, tài khoản Leader). Tham khảo trước khi làm: [dickwu/apple-design-skill](https://github.com/dickwu/apple-design-skill) (luật HIG cho mobile, chưa có license nên chỉ đọc, không chép vào repo) và [flutter/agent-plugins](https://github.com/flutter/agent-plugins) (BSD-3).

| # | Luật |
|---|---|
| M1 | Tab bar **nổi** màu xanh đen (A+ 01/12), ≤ 5 tab, tab chỉ để đi, không làm thao tác. Tab đang mở là viên trắng có chữ, tab khác chỉ có icon (nhấn giữ hiện tên, TalkBack đọc tên + số mới). Số mới: Alerts (thông báo), Jobs (việc chờ trả lời). Chạm lại tab đang mở = về màn đầu của tab. Nội dung chạy dưới thanh và mờ dần. |
| M2 | Tiêu đề lớn (30 px) thu vào thanh trên khi cuộn; kéo xuống để tải lại. Dòng dưới tiêu đề là **phát hiện từ dữ liệu** (web U5). Hai màn home có header riêng (lời chào / ngày) thay cho tiêu đề lớn. |
| M3 | Mỗi màn hình **1 nút chính**, cao 52, dải màu thương hiệu. Màn mở chồng lên (chi tiết, form): ghim ở đáy. **Màn có tab bar: đặt ở đầu nội dung** (tab bar nổi không chừa chỗ ghim). Thao tác phụ nằm trong **một** nút "…" (bottom sheet), không lặp lại ở chỗ khác; không có thao tác phụ thì không hiện "…". |
| M4 | Form và thao tác mở bằng **bottom sheet** (có thanh kéo, vuốt xuống để đóng, có nút Back). Hộp thoại chỉ dùng cho việc khó hoàn tác (đăng xuất) và xác nhận ảnh. |
| M5 | Danh sách nhóm bo 14, viền 1 px; dòng chạm được ≥ 48 dp. Dòng case: ô icon loại lỗi bên trái, pill trạng thái bên phải (không cần mũi tên ›); dòng thông tin khác vẫn có ›. Chọn từ danh sách thay vì gõ (`PickerField`, có ô tìm khi > 8 mục; loại lỗi ở form gửi yêu cầu là các chip). Không đặt link "See all" / "All jobs" trùng với một tab. |
| M6 | Trạng thái = pill có chấm (web U4); cam chỉ cho quá hạn / lỗi; số việc đang chờ mình tô xanh. Mã case / thiết bị dùng chữ đơn cách. |
| M7 | Khối nào cũng có đủ: đang tải (thanh xám, không shimmer), lỗi (1 câu + Retry), rỗng (khung nét đứt + 1 câu). |
| M8 | Rung nhẹ khi bấm nút chính / đổi lựa chọn / thao tác thành công; không dùng rung làm tín hiệu duy nhất. Có chế độ tối theo máy. |
| M9 | Chuyển động **nhẹ** (`shared/motion.dart`, token `Motion` trong theme): khối đầu màn hiện dần lần lượt (≤ 400 ms), số đếm lên, chấm bước đang làm nhấp nháy, quầng sáng chậm ở đăng nhập, màn mới phóng ra từ màn dưới, các bước form trượt ngang. Bật "Remove animations" của Android thì tất cả hiện ngay. Không thêm chuyển động trang trí khác. |
| M10 | Màu theo **nhóm lỗi** (`FaultIcon`): Air conditioning xanh, Water cyan, Electrical vàng, mọi nhóm khác xám (Elevator, Doors and locks, Ceiling and walls, Fire safety vẫn có icon riêng). Bảo trì định kỳ dùng icon lịch. Màu này chỉ ở ô icon và thanh "What you reported", không tô cả dòng. |
| M11 | AI chỉ gợi ý (CLAUDE.md): ở form gửi yêu cầu, loại lỗi AI gợi ý có dấu ✦ nhưng **khách phải chạm mới chọn**; mức khẩn gợi ý chỉ hiện chữ "suggested". |
| M12 | **Dải đầu màn** (Leader chọn hướng 3 ngày 01/12, mockup https://claude.ai/artifact/9mRvhfFYZdaEviBjTdHjnm): phần đầu mọi trang là dải xanh đen (`AppColors.hero`, cùng màu tab bar) có lưới bản vẽ 24 dp và quầng cyan thở chậm, bo tròn ở đáy (`shared/hero_band.dart`: `HeroBand`, `HeroBackdrop`). Tiêu đề, lời chào, dòng tóm tắt (M2) và nút chính của home nằm trong dải, chữ trắng; thẻ trắng bắt đầu ngay dưới (ở home đè lên mép dải 22 dp). `LargeTitlePage` nhận `summary` để in dòng tóm tắt trong dải; app bar mặc định xanh đen chữ trắng, thanh trạng thái chữ sáng. Đăng nhập: cả màn là nền xanh đen có lưới, logo lớn ở giữa, form trên thẻ trắng nổi ở đáy (khối logo chiếm phần cao còn thừa, nên không có vùng trống). |

Font: **Be Vietnam Pro** giống web, 4 độ đậm 400 / 500 / 600 / 700, file TTF trong `assets/fonts/` (SIL OFL 1.1, giấy phép ở `assets/fonts/OFL.txt`, tải từ github.com/google/fonts ngày 26/11). Icon app (26/11): `docs/design/brand/smartmaint-app-icon-1024.png` chép sang `assets/icon/app_icon.png`, sinh bằng `flutter_launcher_icons` (dev dependency, Leader duyệt 26/11; cấu hình cuối `pubspec.yaml`): icon thường + adaptive icon Android (nền `#0f1b2d`) và icon web. Đổi icon gốc thì chạy lại `dart run flutter_launcher_icons`.

## Còn để sau

- Push notification khi app đã đóng (FCM): cần Firebase, bảng device token, sửa luồng gửi thông báo ở lõi backend. Khi app đang mở thì đã có realtime qua WebSocket (`core/realtime.dart` + `app/realtime_bridge.dart`, quy ước ở `docs/architecture/CONVENTIONS.md` mục 2.4): thông báo, danh sách / chi tiết case cập nhật ngay; tài khoản bị khoá hoặc admin reset mật khẩu thì app tự đăng xuất.
- Mở deep link `https://…/qr/assets/:id` thẳng vào app (Android App Links).
- Chưa kiểm tra trên máy Android thật / emulator; các thao tác ghi (tạo case, đổi trạng thái, cập nhật task, chi phí) chưa chạy thử vì API local đang dùng chung DB Supabase với bản live.
