# Dữ liệu mẫu demo luồng F1 và F3

Soạn 25/11/2026 theo dữ liệu đang có trên web thật (https://smartmaint-one.vercel.app, Supabase dùng chung) và logic web
ở commit `2dbda94` (01/12: đăng nhập chỉ bằng email). Giao diện chỉ có tiếng Anh nên dữ liệu nhập vào cũng để tiếng Anh, copy thẳng từ các khối bên dưới.

Câu chuyện xuyên suốt: ban quản lý nhận thêm tòa **Sunrise Tower** (F1), rồi khách thuê ở tòa này báo sự cố và được xử lý
đến khi đóng case (F3).

---

## 0. Trước khi demo

- [ ] Mở sẵn 4 cửa sổ ẩn danh (hoặc 4 trình duyệt khác nhau) để đăng nhập 4 vai cùng lúc: Admin, Staff, Manager,
      Customer, Technician dùng lại cửa sổ Customer sau khi đăng xuất.
- [ ] Kiểm tra mail gửi được (Brevo trên Railway): tài khoản mới sẽ nhận mật khẩu tạm qua email.
- [ ] Chuẩn bị 3–4 ảnh trên máy: máy lạnh, bóng đèn, bình nước nóng bị rỉ, hóa đơn (chụp tờ giấy bất kỳ cũng được).
- [ ] Tòa `Sunrise Tower` chưa tồn tại (đã kiểm tra 25/11). Nếu tập dượt trước thì đổi tên khi demo thật,
      ví dụ `Sunrise Tower 2`, vì tên tòa đã xóa vẫn bị giữ.

### Tài khoản có sẵn

Mật khẩu chung của các tài khoản mẫu: xem dòng đầu file `database/Data.sql`. **Đăng nhập chỉ bằng email** (từ 01/12,
out-scope 24): nhập số điện thoại sẽ báo sai email hoặc mật khẩu.

| Vai | Tên | Email đăng nhập |
|---|---|---|
| Administrator | Ly Thanh Son | lythanhson.88@gmail.com |
| Facility Manager | Hoang Thi Thu Ha | hoangthuha.85@gmail.com |
| Facility Staff | Pham Quang Vinh | phamquangvinh.91@gmail.com |
| Facility Staff | Nguyen Van Tuan | nguyenvantuan.93@gmail.com |
| Facility Staff | Truong Quoc Dat | truongquocdat.92@gmail.com |
| Technician | Tran Minh Khoa (Electrical, HVAC) | tranminhkhoa.95@gmail.com |
| Technician | Vo Thanh Long (Plumbing, General repair) | vothanhlong.96@gmail.com |
| Customer | Bui Thi Ngoc Anh | buingocanh.97@gmail.com |

### Email cho tài khoản mới

Dùng địa chỉ Gmail có dấu `+`: mọi mail gửi tới `minhtritradetf+<chữ bất kỳ>@gmail.com` đều về chung hộp thư
`minhtritradetf@gmail.com`, nên mở một hộp thư là đọc được mật khẩu tạm của mọi tài khoản mới. Mỗi địa chỉ `+...`
vẫn được hệ thống coi là một email riêng.

---

## F1 · Tòa nhà, thiết bị và danh mục

### Bước 1 – Admin tạo tài khoản (Accounts → New account)

**Kỹ thuật viên mới**

```
Full name:   Hoang Van Nam
E-mail:      minhtritradetf+nam@gmail.com
Phone:       0912345601   (chỉ để liên hệ, không dùng đăng nhập)
Role:        Technician
Specialties: HVAC, Elevator
Hourly rate (VND): 85000
```

**Khách thuê mới**

```
Full name:   Nguyen Thi Mai
E-mail:      minhtritradetf+mai@gmail.com
Phone:       0912345602   (chỉ để liên hệ, không dùng đăng nhập)
Role:        Customer
```

Điểm cần nói: không có tự đăng ký; tài khoản chỉ đăng nhập bằng email, SĐT chỉ là thông tin liên hệ; mật khẩu tạm gửi
qua email; người dùng phải đổi mật khẩu ở lần đăng nhập đầu.
Mở hộp thư cho hội đồng xem mail "Your SmartMaint account".

### Bước 2 – Admin xem danh mục (Catalog) – chỉ xem, không cần sửa

- Fault category có gắn asset type: `Not cooling` và `Water dripping from unit` chỉ hiện khi khách chọn máy lạnh,
  `Light not working` chỉ hiện với đèn; các lỗi chung (`Leaking pipe or tap`, `Door or lock broken`…) hiện với mọi asset.
- Specialties: Electrical, Plumbing, HVAC, Elevator, General repair.

### Bước 3 – Staff lập danh sách thay đổi trên cây (Asset changes → New change list)

Đăng nhập `phamquangvinh.91@gmail.com`. Danh sách tự đặt tên `Changes of <ngày>` và tự lưu sau mỗi thao tác, không cần nhập tên.
Dùng các nút `New building`, `New floor`, `New room`, `New asset` trên cây.

**3a. Thêm tòa mới** (`New building`)

```
Building name: Sunrise Tower
Address:       25 Nguyen Hue, Ben Nghe Ward, District 1, Ho Chi Minh City
```

| Tầng | Phòng | Asset trong phòng |
|---|---|---|
| G | Lobby | Passenger elevator S1 (#EV-S1) |
| G | Restroom G | – |
| 8 | 801 | Split AC Daikin 2HP (#AC-801); LED ceiling panel (#LT-801) |
| 8 | 802 | *(cố ý để trống – Manager sẽ từ chối vì thiếu máy lạnh, xem bước 4)* |
| 8 | Pantry 8 | Water heater Ariston 30L (#WH-801) |

Chi tiết từng asset:

| Name | Type | Manufacturer | Copyrighted | Warranty until |
|---|---|---|---|---|
| Passenger elevator S1 (#EV-S1) | Passenger elevator | Mitsubishi Electric | Yes | 2030-12-31 |
| Split AC Daikin 2HP (#AC-801) | Split air conditioner | Daikin | Yes | 2027-12-31 |
| LED ceiling panel (#LT-801) | LED ceiling light | Panasonic | No | 2026-12-31 |
| Water heater Ariston 30L (#WH-801) | Water heater | Ariston | Yes | 2027-06-30 |

**3b. Dọn dữ liệu thử ở SmartMaint Tower A** (để demo xóa)

- Room `201` ở Floor `1`: bấm `Mark for deletion` cho asset `disajfnas`, room `201` và Floor `1`.
  Tất cả chưa dính case nào nên xóa được. Trên cây chúng vẫn nằm đúng chỗ, chỉ bị đánh dấu "sẽ xóa".

**3c. Riverside Office B** – Floor `2` đang chưa có phòng: thêm room `201` và `202`.

Điểm cần nói: cây tự lưu sau mỗi thao tác; chấm đỏ đi ngược từ asset lên phòng, tầng, tòa để biết chỗ nào có thay đổi;
xóa / chuyển không làm mất vị trí cũ trên cây cho tới khi Manager duyệt. Xong thì bấm **Review and send** rồi
**Send for approval**.

### Bước 4 – Manager từ chối lần 1 (Asset changes → mở danh sách)

Đăng nhập `hoangthuha.85@gmail.com`, vào Asset changes, mở danh sách đang chờ duyệt, xem cây thay đổi, bấm **Reject**:

```
Reason: Room 802 has no air conditioner in the list. Please add it before I approve.
```

### Bước 5 – Staff sửa và gửi lại

Mở lại danh sách, thêm vào room `802`:

| Name | Type | Manufacturer | Copyrighted | Warranty until |
|---|---|---|---|---|
| Split AC Mitsubishi 1.5HP (#AC-802) | Split air conditioner | Mitsubishi Electric | Yes | 2026-06-30 |

Bấm **Review and send** → **Send for approval** để gửi duyệt lại.

### Bước 6 – Manager duyệt

Bấm **Approve**. Hệ thống áp dụng cả danh sách một lần:
- Sunrise Tower xuất hiện ở Buildings; Hoang Thi Thu Ha (Manager duyệt) phụ trách tòa. Tòa **chưa có Staff** (từ 09/12
  hệ thống không tự gán Staff đề xuất): Admin gán ở bước 7. Trước bước 7, Vinh không thấy tòa mới.
- Mỗi asset mới có mã `AS-0000xx` và mã QR. **Ghi lại mã của `#AC-801`, `#EV-S1`, `#WH-801`** để dùng ở F3.
- Tower A không còn Floor 1; Riverside B Floor 2 có room 201, 202.

### Bước 7 – Admin gán Staff chính và Staff dự phòng

Một Staff chỉ làm **Primary của một tòa** (từ 25/12); Vinh và Tuan đã là Primary nên tòa mới giao cho Dat.
Accounts → `Truong Quoc Dat` → Edit → Buildings: thêm `Sunrise Tower`, **Primary**.
Accounts → `Pham Quang Vinh` → Edit → Buildings: thêm `Sunrise Tower`, Backup. Tòa có Staff chính và Staff dự phòng
(dự phòng nhận cảnh báo khi case khẩn chưa ai xác nhận sau 10 phút).

---

## F3 · Xử lý sự cố (gồm khẩn cấp và bên thứ 3)

Tất cả case dưới đây ở **Sunrise Tower**. Staff xử lý là `phamquangvinh.91@gmail.com`.

### Case 1 – Máy lạnh không lạnh (luồng chính, đầy đủ từ đầu đến cuối)

**Khách gửi yêu cầu** – đăng nhập tài khoản mới `minhtritradetf+mai@gmail.com` (mật khẩu tạm trong mail, đổi mật khẩu
ở lần đầu). New request:

```
Building:       Sunrise Tower
Floor:          8
Room:           801
Asset:          Split AC Daikin 2HP (#AC-801)   (hoặc gõ Asset code AS-0000xx đã ghi ở bước 6)
Fault category: Air conditioning · Not cooling
Urgency:        Normal
Short title:    AC in room 801 is not cooling
Description:    The air conditioner runs but only blows warm air since this morning. The remote is set to 22°C
                but the room is about 31°C. Five people are working in the room.
Photos:         ảnh máy lạnh
```

Điểm cần nói: AI gợi ý loại lỗi và mức độ, khách vẫn tự chọn. Case vào trạng thái **Pending**.

**Staff duyệt và giao việc** – mở case → **Approve and assign**:

```
Urgency:       Normal
Technician:    Hoang Van Nam (hoặc bấm "Suggest with AI" để AI gợi ý)
Planned start: hôm demo, 1 giờ sau giờ hiện tại
Planned end:   2 giờ sau Planned start
Tasks:
  1. Check refrigerant pressure
  2. Clean the filters and the indoor coil
  3. Test cooling at 22°C for 15 minutes
```

Điểm cần nói: khung chọn KTV chỉ hiện người đang rảnh, đúng chuyên môn trước, kèm giờ bắt đầu và deadline các việc
chưa làm; "View all available technicians" để xem hết. Expected due = Planned start + 24 giờ (SLA mức Normal).

**KTV làm việc** – đăng nhập `minhtritradetf+nam@gmail.com`:
1. **Accept job** → đổi Status thành **In progress** (đồng hồ giờ làm bắt đầu chạy).
2. Cập nhật task:

| Task | Status | Note | Ảnh (caption) |
|---|---|---|---|
| 1 | Pass | Pressure was low. Topped up R32 refrigerant. | Gauge after top-up |
| 2 | Pass | Filters were very dusty, cleaned and dried. | Clean filter |
| 3 | Pass | Room reached 24°C after 15 minutes. | – |

3. **Add cost**:

```
Title:          R32 refrigerant top-up
Amount (VND):   650000        (ô tự đổi thành 650 000)
Description:    0.5 kg R32 bought at the supplier near the building
Receipt number: HD-0215
Receipt photo:  ảnh hóa đơn
```

4. Status → **Completed**.

**Staff kiểm tra và đóng**
1. **Enter costs**: thêm một dòng

```
Title:        Spare filter
Amount (VND): 120000
Description:  Spare filter kept in the pantry store
```

   Ảnh hóa đơn của KTV hiện đầu tiên, bấm vào để phóng to; tổng chi phí 770 000 VND.
2. Edit → Status change: **Close** → case **Closed**, chỉ còn xem.

**Khách đánh giá** – Rate the service: 5 sao, `Fixed quickly and the technician explained everything. Thank you!`

### Case 2 – Yêu cầu trùng (từ chối vì Duplicate, khách được theo dõi case gốc)

Làm ngay sau khi Case 1 được duyệt (trước khi đóng). Đăng nhập `buingocanh.97@gmail.com`:

```
Building / Floor / Room: Sunrise Tower / 8 / 801
Asset:          Split AC Daikin 2HP (#AC-801)
Fault category: Air conditioning · Not cooling
Urgency:        High
Short title:    Air conditioner broken in 801
Description:    It is very hot in room 801, the AC does not work.
```

Staff → **Reject**: Reason `Duplicate`, The case it repeats: Case 1, tick **Let this customer follow that case**,
Note to the customer: `Your colleague already reported this. We are fixing it and you will be told when it is done.`
Điểm cần nói: case trùng vẫn xem được nhưng không tính vào số liệu thống kê; khách thứ hai thành follower của Case 1.

### Case 3 – Khẩn cấp: kẹt thang máy (F4 nằm trong F3)

Đăng nhập `minhtritradetf+mai@gmail.com`:

```
Building / Floor / Room: Sunrise Tower / G / Lobby
Asset:          Passenger elevator S1 (#EV-S1)
Fault category: Elevator · Person stuck in elevator
Urgency:        Emergency
Short title:    Two people stuck in elevator S1
Description:    Elevator S1 stopped between floor G and floor 2 with two people inside. They pressed the alarm
                button and can talk through the intercom. Nobody is hurt.
```

1. Staff chính (đăng nhập Truong Quoc Dat) nhận thông báo ngay (chuông góc phải). Điểm cần nói: 10 phút chưa ai xác
   nhận thì báo Staff dự phòng (Pham Quang Vinh), 30 phút thì báo Manager.
2. Staff **Approve and assign**: Technician `Hoang Van Nam` (chuyên môn Elevator), Tasks: `Release the passengers`,
   `Find why the elevator stopped`. Rồi bấm **Acknowledge**.
3. Staff thêm nhật ký (**Add to log**):
   - `Called the Mitsubishi Electric hotline, their engineer is on the way.`
   - `Passengers released at 10:12, both are fine.`
4. KTV: Accept job → In progress → task 1 Pass (`Opened the doors manually with the release key.`), task 2 Pass
   (`Door sensor on floor 2 was dirty, cleaned it, ran 10 test trips.`) → Completed.
5. Staff: Edit → Close → **Post-incident report**:

```
Damage:            No injuries. Elevator S1 was out of service for 25 minutes.
Cause and lessons: Dirty door sensor on floor 2 stopped the car. Add a monthly sensor cleaning to the elevator plan.
What next:         Create a preventive maintenance plan for elevator S1 (F2).
```

### Case 4 – Bình nước nóng rỉ, cần bên thứ 3 (F5 nằm trong F3)

Đăng nhập `buingocanh.97@gmail.com`:

```
Building / Floor / Room: Sunrise Tower / 8 / Pantry 8
Asset:          Water heater Ariston 30L (#WH-801)
Fault category: Water · Leaking pipe or tap
Urgency:        High
Short title:    Water heater leaking in pantry 8
Description:    Water is dripping from the bottom of the water heater and the floor is wet. We turned it off
                at the switch.
Photos:         ảnh bình nước nóng
```

1. Staff **Approve and assign**: Technician `Vo Thanh Long` (Plumbing), Tasks: `Find the leak`, `Fix or replace the leaking part`.
2. KTV: Accept job → In progress → task 1 Pass (`The tank itself is cracked at the bottom.`) → **Needs outside party**:

```
What is wrong:                     The inner tank is cracked; it cannot be repaired on site.
Why it needs an outside party:     The heater is under Ariston warranty until 2027-06-30. Opening it ourselves would void it.
Photos:                            ảnh vết nứt
```

3. Staff liên hệ Ariston (ngoài hệ thống) → **Hand to outside party**, rồi trong danh sách task đánh dấu task 2 do bên thứ 3 làm.
   Điểm cần nói: KTV không sửa được task đã giao bên thứ 3; hệ thống không quản lý báo giá / hợp đồng bên thứ 3
   (out of scope).
4. KTV báo Completed → Staff Close.

### Case 5 (tùy chọn) – Khách báo "chưa sửa xong"

Sau khi Case 1 đã Closed, đăng nhập `minhtritradetf+mai@gmail.com`, mở Case 1 → **Still not fixed**:
`The AC is warm again since yesterday afternoon.` → Staff bấm **Reopen for the customer** → case thành **Reopened**,
về lại KTV (hoặc **Decline report** kèm lý do).
Điểm cần nói: chỉ báo được trong 7 ngày sau khi đóng.

### Case 6 (tùy chọn) – Đổi KTV giữa chừng

Với một case KTV đã Accept job: Staff → Edit → **Reassign** sang KTV khác. Case cũ đóng, giữ đủ danh sách task (task dở ghi
"Moved to the new case"), case mới nối về case cũ và nhận các task chưa xong. Case cũ không mở lại được.

---

## Thứ tự gợi ý khi demo (khoảng 20 phút)

1. F1 bước 1 → 7 (~7 phút).
2. Case 1 tới bước Staff duyệt → làm Case 2 (trùng) → quay lại Case 1 cho KTV làm và đóng (~7 phút).
3. Case 3 khẩn cấp (~3 phút).
4. Case 4 bên thứ 3 (~3 phút).
5. Nếu còn giờ: Case 5, Case 6, rồi mở trang Home của Manager / Analytics để thấy số liệu thay đổi (F6).
