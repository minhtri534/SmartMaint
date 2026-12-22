# Sao lưu và phục hồi dữ liệu

Dữ liệu nằm ở 2 nơi trên Supabase: **Postgres** (mọi bảng) và **Storage** (bucket `smartmaint`, ảnh của case). Bản sao lưu database **không** chứa ảnh.

## Khi nào sao lưu

- Trước mỗi lần chạy migration (`database/Schema.sql`) lên Supabase.
- Trước buổi demo / bảo vệ, và trước khi reset dữ liệu demo.

## Sao lưu database

Dùng **Session pooler (port 5432)**; `pg_dump` không chạy qua Transaction pooler (6543). Lấy host và user ở Supabase > Connect. Lệnh sẽ hỏi mật khẩu, đừng gõ mật khẩu vào lệnh.

```bash
docker run --rm -it -v "${PWD}:/backup" postgres:17 \
  pg_dump -h <host> -p 5432 -U <user> -d postgres -n public -Fc -f /backup/smartmaint_<yyyymmdd>.dump
```

Cất file ngoài repo (có dữ liệu cá nhân và hash mật khẩu), **không commit**.

## Thử phục hồi (vào Postgres Docker trên máy, không đụng bản live)

```bash
docker compose up -d
docker compose exec db createdb -U smartmaint smartmaint_restore
docker run --rm -it -v "${PWD}:/backup" postgres:17 \
  pg_restore -h host.docker.internal -p 5432 -U smartmaint -d smartmaint_restore --no-owner --no-privileges /backup/smartmaint_<yyyymmdd>.dump
```

Kiểm tra: đếm dòng `accounts`, `cases`, `audit_logs` và so với bản live. Báo lỗi "schema public already exists" thì bỏ qua được.

## Phục hồi bản live

1. Báo nhóm ngừng dùng, tạm dừng service API trên Railway.
2. Sao lưu lại trạng thái hiện tại (kể cả khi đang hỏng).
3. Phục hồi vào một **project Supabase mới**, kiểm tra xong mới đổi `ConnectionStrings__Default` trên Railway. Không ghi đè project đang chạy.
4. Mở lại API, xem `/health` trả `Healthy`, rồi đăng nhập thử.

## Ảnh trong Storage

Tải cả bucket `smartmaint` về một thư mục (Supabase > Storage, hoặc Supabase CLI). Khi phục hồi phải giữ nguyên đường dẫn `thư mục/năm/tháng/tên file`, vì database chỉ lưu đường dẫn.

## `/health` báo gì

- `Healthy`: nối được database và đủ migration.
- `Unhealthy` (503): mất kết nối, hoặc **thiếu migration**. Tên migration thiếu nằm trong log của Railway; chạy `database/Schema.sql` rồi thử lại.
- Railway: Settings > Deploy > Healthcheck Path = `/health`, để bản mới thiếu migration không thay bản đang chạy.

## Mã tham chiếu khi lỗi

Lỗi bất ngờ trên web có dòng `Reference: XXXXXXXX`. Tìm mã đó trong log của Railway để thấy lỗi đầy đủ, người dùng và địa chỉ API.
