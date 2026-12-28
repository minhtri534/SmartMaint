-- ============================================================================
-- SmartMaint — seed data (Data.sql)
-- Single source of seed data: run automatically by the API on local start
-- (Database__MigrateAndSeedOnStartup=true) and submitted with Report 4/5.
-- Tables follow ERD v5 (Drive, logical page); differences: docs/database/ERD_v5_Thay_Doi_Khi_Code.md.
--
-- Rules:
--   * Idempotent: every INSERT ends with ON CONFLICT ... DO NOTHING (or is guarded), so the file can run any number of times.
--   * Places and assets are guarded by NOT EXISTS, deleted / retired rows included: one the demo deleted does not come back.
--   * Never insert id values (identity ALWAYS); reference other rows by their natural key (username, name, code).
--   * Only states the app itself can make (one exception: the seed has no photo files).
--   * Lookup tables (roles, case_statuses) are filled by the migration, not here.
--   * One section per table, in FK order. Each flow owner appends the section for their own tables.
--   * DEMO DATA ONLY — no real people, no real passwords.
--
-- Demo accounts — sign in with the e-mail of the list below (Outscope 24: no username, no phone number) —
-- all use the password:  Smartmaint@2026
--   admin        Administrator
--   manager      Facility Manager (both buildings)
--   staff        Facility Staff, primary for SmartMaint Tower A
--   tuan         Facility Staff, primary for Riverside Office B, backup for Tower A
--   dat          Facility Staff, backup for Riverside Office B (free to be the primary of a new building)
--   technician   Maintenance Technician (electrical, HVAC)
--   duc          Maintenance Technician (electrical)
--   long         Maintenance Technician (plumbing, general repair)
--   customer     Customer (An Phat Co.); a customer may report in any room
--   bao          Customer (Lumen Studio)
--   lan          Customer (Vista Law)
--   hoa          Customer (Minh Long JSC)
--   newuser      Customer, must_change_password = true (to demo AUTH-04)
-- ============================================================================

-- ---------------------------------------------------------------------------
-- buildings, floors, rooms  (owner: Huy — F1)
-- ---------------------------------------------------------------------------
INSERT INTO buildings (name, address)
SELECT n.name, n.address
FROM (VALUES ('SmartMaint Tower A', '12 Nguyen Hue, District 1'),
             ('Riverside Office B', '88 Ton Duc Thang, District 1')) AS n(name, address)
WHERE NOT EXISTS (SELECT 1 FROM buildings b WHERE b.name = n.name);

-- Council 21/12: building specs (floors, rooms and lifts are counted by the API, not stored).
UPDATE buildings b
SET area_m2 = s.area, basement_floors = s.basements, stair_count = s.stairs, year_in_use = s.year_in_use
FROM (VALUES ('SmartMaint Tower A', 18500.00, 2, 2, 2016),
             ('Riverside Office B',  6200.00, 1, 1, 2009)) AS s(name, area, basements, stairs, year_in_use)
WHERE b.name = s.name AND b.area_m2 IS NULL;

INSERT INTO floors (building_id, floor_number)
SELECT b.id, f.floor_number
FROM (VALUES ('SmartMaint Tower A', 'G'),
             ('SmartMaint Tower A', '5'),
             ('SmartMaint Tower A', '12'),
             ('Riverside Office B', '3')) AS f(building, floor_number)
JOIN buildings b ON b.name = f.building AND b.deleted_at IS NULL
WHERE NOT EXISTS (SELECT 1 FROM floors x WHERE x.building_id = b.id AND x.floor_number = f.floor_number);

INSERT INTO rooms (floor_id, room_number)
SELECT fl.id, r.room_number
FROM (VALUES ('SmartMaint Tower A', 'G',  'Lobby'),
             ('SmartMaint Tower A', 'G',  'Restroom G'),
             ('SmartMaint Tower A', 'G',  'Electrical room'),
             ('SmartMaint Tower A', '5',  '501'),
             ('SmartMaint Tower A', '5',  '502'),
             ('SmartMaint Tower A', '5',  'Corridor 5'),
             ('SmartMaint Tower A', '12', '1201'),
             ('SmartMaint Tower A', '12', 'Meeting room 12'),
             ('Riverside Office B', '3',  '301'),
             ('Riverside Office B', '3',  '302')) AS r(building, floor_number, room_number)
JOIN buildings b ON b.name = r.building AND b.deleted_at IS NULL
JOIN floors fl ON fl.building_id = b.id AND fl.floor_number = r.floor_number AND fl.deleted_at IS NULL
WHERE NOT EXISTS (SELECT 1 FROM rooms x WHERE x.floor_id = fl.id AND x.room_number = r.room_number);

-- Council 21/12: rooms that are not rented. Common = shared space; technical = staff and technicians only.
UPDATE rooms SET kind = 'common'
WHERE room_number IN ('Lobby', 'Restroom G', 'Corridor 5', 'Meeting room 12') AND kind = 'leased';
UPDATE rooms SET kind = 'technical' WHERE room_number = 'Electrical room' AND kind = 'leased';

-- Team note 23/12: the area of a room or a common area, in m2.
UPDATE rooms r SET area_m2 = s.area
FROM (VALUES ('Lobby', 240.00), ('Restroom G', 36.00), ('Electrical room', 28.00), ('501', 85.00), ('502', 110.00),
             ('Corridor 5', 64.00), ('1201', 180.00), ('Meeting room 12', 45.00), ('301', 95.00), ('302', 120.00)) AS s(name, area)
WHERE r.room_number = s.name AND r.area_m2 IS NULL;

-- ---------------------------------------------------------------------------
-- accounts + actor tables (customers, staff, technicians, managers, admins)  (owner: Trí — core)
-- password_hash = ASP.NET Core Identity v3 (PBKDF2-HMAC-SHA512, 100 000 iterations)
-- Every account also gets a row (same id) in the table of its role.
-- ---------------------------------------------------------------------------
INSERT INTO accounts (username, full_name, email, phone_number, role_id, status, password_hash, must_change_password, failed_login_count)
SELECT a.username, a.full_name, a.email, NULL, r.id, 'active', a.hash, a.must_change, 0
FROM (VALUES
    ('admin',      'Ly Thanh Son',         'lythanhson.88@gmail.com',      'admin',      false,
     'AQAAAAIAAYagAAAAECzsqwdj++qsn/kHW6W2sDWOqw+6uEdg6WhjSwdlhYf0yZJONrgOnyikQjbVPluNOg=='),
    ('manager',    'Hoang Thi Thu Ha',     'hoangthuha.85@gmail.com',      'manager',    false,
     'AQAAAAIAAYagAAAAEKJ0YOEksCjFB/AuvGDzBw9cDZV6r+Aw6TQ5H3IXY6rRK/ib0dJAM2F3S/E6ZVTCcA=='),
    ('staff',      'Pham Quang Vinh',      'phamquangvinh.91@gmail.com',   'staff',      false,
     'AQAAAAIAAYagAAAAEA0mgM6d1JJNIWBoFNFIEyvDF+GUDFklW9VZIoY6HP8tnqvsBq1HuTPy++blx3jRCg=='),
    ('tuan',       'Nguyen Van Tuan',      'nguyenvantuan.93@gmail.com',   'staff',      false,
     'AQAAAAIAAYagAAAAEA0mgM6d1JJNIWBoFNFIEyvDF+GUDFklW9VZIoY6HP8tnqvsBq1HuTPy++blx3jRCg=='),
    ('technician', 'Tran Minh Khoa',       'tranminhkhoa.95@gmail.com',    'technician', false,
     'AQAAAAIAAYagAAAAEHZA3bhJRxkdFqUtQQ0KwuwElOGqJUqQP+W4QRZNS68j3k9jq4EZBwc/E7tmZwyeaA=='),
    ('duc',        'Pham Minh Duc',        'phamminhduc.94@gmail.com',     'technician', false,
     'AQAAAAIAAYagAAAAEHZA3bhJRxkdFqUtQQ0KwuwElOGqJUqQP+W4QRZNS68j3k9jq4EZBwc/E7tmZwyeaA=='),
    ('long',       'Vo Thanh Long',        'vothanhlong.96@gmail.com',     'technician', false,
     'AQAAAAIAAYagAAAAEHZA3bhJRxkdFqUtQQ0KwuwElOGqJUqQP+W4QRZNS68j3k9jq4EZBwc/E7tmZwyeaA=='),
    ('customer',   'Bui Thi Ngoc Anh',     'buingocanh.97@gmail.com',      'customer',   false,
     'AQAAAAIAAYagAAAAEPsUi5sdT96poC9UdjfZNigi6qmwILSyfugb8LnNojE3ZI9BVv6AC/+XdMxCKtFg7w=='),
    ('bao',        'Tran Quoc Bao',        'tranquocbao.92@gmail.com',     'customer',   false,
     'AQAAAAIAAYagAAAAEPsUi5sdT96poC9UdjfZNigi6qmwILSyfugb8LnNojE3ZI9BVv6AC/+XdMxCKtFg7w=='),
    ('lan',        'Do Ngoc Lan',          'dongoclan.98@gmail.com',       'customer',   false,
     'AQAAAAIAAYagAAAAEPsUi5sdT96poC9UdjfZNigi6qmwILSyfugb8LnNojE3ZI9BVv6AC/+XdMxCKtFg7w=='),
    ('hoa',        'Le Thi Hoa',           'lethihoa.99@gmail.com',        'customer',   false,
     'AQAAAAIAAYagAAAAEPsUi5sdT96poC9UdjfZNigi6qmwILSyfugb8LnNojE3ZI9BVv6AC/+XdMxCKtFg7w=='),
    ('newuser',    'Dinh Gia Bach',        'dinhgiabach.2000@gmail.com',   'customer',   true,
     'AQAAAAIAAYagAAAAEHiuxRI8CvJ7xMnmYzN7viZFj+kAQr6Lv1NcH4KM8pcKuiKPU4Nhyj44vcPci27zFQ=='),
    ('dat',        'Truong Quoc Dat',      'truongquocdat.92@gmail.com',   'staff',      false,
     'AQAAAAIAAYagAAAAEA0mgM6d1JJNIWBoFNFIEyvDF+GUDFklW9VZIoY6HP8tnqvsBq1HuTPy++blx3jRCg==')
) AS a(username, full_name, email, role, must_change, hash)
JOIN roles r ON r.name = a.role
ON CONFLICT (username) DO NOTHING;

-- A few contact numbers (stored as digits; they do not sign in):
UPDATE accounts AS a
SET phone_number = p.phone
FROM (VALUES ('admin', '0900000001'), ('manager', '0900000002'), ('staff', '0900000003'),
             ('technician', '0900000005'), ('customer', '0900000008')) AS p(username, phone)
WHERE a.username = p.username AND a.phone_number IS NULL;

INSERT INTO admins (id)
SELECT a.id FROM accounts a JOIN roles r ON r.id = a.role_id WHERE r.name = 'admin'
ON CONFLICT (id) DO NOTHING;

INSERT INTO managers (id)
SELECT a.id FROM accounts a JOIN roles r ON r.id = a.role_id WHERE r.name = 'manager'
ON CONFLICT (id) DO NOTHING;

INSERT INTO staff (id)
SELECT a.id FROM accounts a JOIN roles r ON r.id = a.role_id WHERE r.name = 'staff'
ON CONFLICT (id) DO NOTHING;

-- hourly_rate in VND (E9)
INSERT INTO technicians (id, hourly_rate)
SELECT a.id, t.rate
FROM (VALUES ('technician', 90000), ('duc', 80000), ('long', 75000)) AS t(username, rate)
JOIN accounts a ON a.username = t.username
ON CONFLICT (id) DO NOTHING;

INSERT INTO customers (id)
SELECT a.id FROM accounts a JOIN roles r ON r.id = a.role_id WHERE r.name = 'customer'
ON CONFLICT (id) DO NOTHING;

-- ---------------------------------------------------------------------------
-- specialties, technician_specialties  (owner: Trí — core)
-- ---------------------------------------------------------------------------
INSERT INTO specialties (name)
VALUES ('Electrical'), ('Plumbing'), ('HVAC'), ('Elevator'), ('General repair')
ON CONFLICT (name) DO NOTHING;

INSERT INTO technician_specialties (technician_id, specialty_id)
SELECT a.id, s.id
FROM (VALUES ('technician', 'Electrical'),
             ('technician', 'HVAC'),
             ('duc',        'Electrical'),
             ('long',       'Plumbing'),
             ('long',       'General repair')) AS t(username, specialty)
JOIN accounts a ON a.username = t.username
JOIN specialties s ON s.name = t.specialty
ON CONFLICT (technician_id, specialty_id) DO NOTHING;

-- ---------------------------------------------------------------------------
-- asset_categories, asset_types, manufacturers, assets  (owner: Huy — F1)
-- has_copyright = only the manufacturer may service it (E4).
-- ---------------------------------------------------------------------------
INSERT INTO asset_categories (code, category_name, description)
VALUES ('HVAC',  'Air conditioning and ventilation', NULL),
       ('ELEC',  'Electrical',                       NULL),
       ('PLUMB', 'Plumbing',                         NULL),
       ('LIFT',  'Elevators',                        NULL),
       ('DOOR',  'Doors and locks',                  NULL)
ON CONFLICT (code) DO NOTHING;

INSERT INTO asset_types (category_id, code, name, description)
SELECT c.id, t.code, t.name, NULL
FROM (VALUES ('HVAC',  'AC-SPLIT', 'Split air conditioner'),
             ('ELEC',  'LIGHT',    'LED ceiling light'),
             ('ELEC',  'DB',       'Distribution board'),
             ('PLUMB', 'HEATER',   'Water heater'),
             ('PLUMB', 'SANITARY', 'Washbasin or toilet'),
             ('LIFT',  'ELEVATOR', 'Passenger elevator'),
             ('DOOR',  'DOORLOCK', 'Door lock')) AS t(category, code, name)
JOIN asset_categories c ON c.code = t.category
ON CONFLICT (code) DO NOTHING;

-- Council 21/12: ceiling lights are counted as lots (one code, a quantity); every other type one by one.
UPDATE asset_types SET tracking = 'bulk' WHERE code = 'LIGHT' AND tracking = 'item';

INSERT INTO manufacturers (name, phone_number, email)
VALUES ('Daikin',              NULL, NULL),
       ('Panasonic',           NULL, NULL),
       ('Ariston',             NULL, NULL),
       ('Mitsubishi Electric', NULL, NULL)
ON CONFLICT (name) DO NOTHING;

-- Every room somebody reports from has an asset: a request always names one (Outscope 23).
INSERT INTO assets (room_id, name, type_id, manufacturer_id, has_copyright, warranty_end_date)
SELECT rm.id, a.name, t.id, m.id, a.copyright, a.warranty::date
FROM (VALUES ('SmartMaint Tower A', '501',        'Split AC Daikin 2HP (#AC-501)',      'AC-SPLIT', 'Daikin',              false, '2027-06-30'),
             ('SmartMaint Tower A', '501',        'LED ceiling panel (#LT-501)',        'LIGHT',    NULL,                  false, NULL),
             ('SmartMaint Tower A', '502',        'Split AC Panasonic 1.5HP (#AC-502)', 'AC-SPLIT', 'Panasonic',           false, '2026-03-31'),
             ('SmartMaint Tower A', 'Restroom G', 'Water heater Ariston 30L (#WH-G1)',  'HEATER',   'Ariston',             false, NULL),
             ('SmartMaint Tower A', '1201',       'Distribution board DB-12 (#EL-12)',  'DB',       NULL,                  false, NULL),
             ('SmartMaint Tower A', 'Restroom G', 'Washbasin 2 (#WB-G2)',               'SANITARY', NULL,                  false, NULL),
             ('SmartMaint Tower A', 'Restroom G', 'Toilet, second stall (#WC-G2)',      'SANITARY', NULL,                  false, NULL),
             ('SmartMaint Tower A', 'Corridor 5', 'LED ceiling light (#LT-C5)',         'LIGHT',    NULL,                  false, NULL),
             ('SmartMaint Tower A', 'Meeting room 12', 'Door lock (#DL-M12)',           'DOORLOCK', NULL,                  false, NULL),
             ('Riverside Office B', '301',        'Distribution board DB-B3 (#EL-B3)',  'DB',       NULL,                  false, NULL),
             -- More assets per type (09/12): a PM plan needs several assets of one type to be worth showing.
             ('SmartMaint Tower A', '1201',       'Split AC Daikin 2HP (#AC-1201)',     'AC-SPLIT', 'Daikin',              false, '2027-12-31'),
             ('SmartMaint Tower A', 'Meeting room 12', 'Split AC Mitsubishi 2.5HP (#AC-M12)', 'AC-SPLIT', 'Mitsubishi Electric', false, '2028-06-30'),
             ('SmartMaint Tower A', '1201',       'LED ceiling panel (#LT-1201)',       'LIGHT',    NULL,                  false, NULL),
             ('SmartMaint Tower A', 'Lobby',      'LED downlight (#LT-LB1)',            'LIGHT',    NULL,                  false, NULL),
             ('SmartMaint Tower A', 'Corridor 5', 'Distribution board DB-05 (#EL-05)',  'DB',       NULL,                  false, NULL),
             ('SmartMaint Tower A', 'Lobby',      'Distribution board DB-G (#EL-G)',    'DB',       NULL,                  false, NULL),
             ('SmartMaint Tower A', 'Restroom G', 'Water heater Ariston 30L (#WH-G2)',  'HEATER',   'Ariston',             false, '2027-03-31'),
             ('SmartMaint Tower A', 'Restroom G', 'Water heater Ariston 15L (#WH-G3)',  'HEATER',   'Ariston',             false, NULL),
             ('SmartMaint Tower A', 'Restroom G', 'Washbasin 1 (#WB-G1)',               'SANITARY', NULL,                  false, NULL),
             ('SmartMaint Tower A', 'Restroom G', 'Toilet, first stall (#WC-G1)',       'SANITARY', NULL,                  false, NULL),
             ('SmartMaint Tower A', '501',        'Door lock (#DL-501)',                'DOORLOCK', NULL,                  false, NULL),
             ('SmartMaint Tower A', '502',        'Door lock (#DL-502)',                'DOORLOCK', NULL,                  false, NULL),
             ('SmartMaint Tower A', '1201',       'Door lock (#DL-1201)',               'DOORLOCK', NULL,                  false, NULL),
             ('SmartMaint Tower A', 'Lobby',      'Passenger elevator 2 (#EV-02)',      'ELEVATOR', 'Mitsubishi Electric', true,  '2028-12-31'),
             ('SmartMaint Tower A', 'Lobby',      'Service elevator (#EV-03)',          'ELEVATOR', 'Mitsubishi Electric', true,  '2028-12-31'),
             ('SmartMaint Tower A', 'Lobby',      'Passenger elevator 1 (#EV-01)',      'ELEVATOR', 'Mitsubishi Electric', true,  '2028-12-31')
) AS a(building, room_number, name, type_code, maker, copyright, warranty)
JOIN buildings b ON b.name = a.building AND b.deleted_at IS NULL
JOIN floors fl ON fl.building_id = b.id AND fl.deleted_at IS NULL
JOIN rooms rm ON rm.floor_id = fl.id AND rm.room_number = a.room_number AND rm.deleted_at IS NULL
JOIN asset_types t ON t.code = a.type_code
LEFT JOIN manufacturers m ON m.name = a.maker
WHERE NOT EXISTS (SELECT 1 FROM assets x WHERE x.room_id = rm.id AND x.name = a.name);

-- Council 21/12: an asset outside the leased rooms, and a lot of lights with a quantity.
INSERT INTO assets (room_id, name, type_id, manufacturer_id, has_copyright, warranty_end_date, quantity)
SELECT rm.id, a.name, t.id, NULL, false, NULL, a.quantity
FROM (VALUES ('Electrical room', 'Main distribution board (#EL-MDB)', 'DB',    1),
             ('Corridor 5',      'LED panel lights, corridor 5 (#LT-C5-LOT)', 'LIGHT', 24)) AS a(room_number, name, type_code, quantity)
JOIN buildings b ON b.name = 'SmartMaint Tower A' AND b.deleted_at IS NULL
JOIN floors fl ON fl.building_id = b.id AND fl.deleted_at IS NULL
JOIN rooms rm ON rm.floor_id = fl.id AND rm.room_number = a.room_number AND rm.deleted_at IS NULL
JOIN asset_types t ON t.code = a.type_code
WHERE NOT EXISTS (SELECT 1 FROM assets x WHERE x.room_id = rm.id AND x.name = a.name);

-- Council 21/12: the older light assets are lots too, so each gets the number of lights it stands for.
UPDATE assets a
SET quantity = q.quantity
FROM (VALUES ('LED ceiling panel (#LT-501)', 4), ('LED ceiling panel (#LT-1201)', 6),
             ('LED downlight (#LT-LB1)', 12), ('LED ceiling light (#LT-C5)', 2)) AS q(name, quantity)
WHERE a.name = q.name AND a.quantity = 1;

-- Council 21/12: the asset's own details on a few assets (the rest are left empty, as in a real hand-over).
UPDATE assets a
SET serial_number = d.serial, model = d.model, production_date = d.made::date, install_date = d.installed::date, specs = d.specs::jsonb
FROM (VALUES ('Split AC Daikin 2HP (#AC-501)',      'DK-2HP-230145', 'FTKC50UVMV', '2022-05-10', '2022-08-15',
              '[{"Name": "Capacity", "Value": "18,000 BTU"}, {"Name": "Refrigerant", "Value": "R32"}]'),
             ('Split AC Daikin 2HP (#AC-1201)',     'DK-2HP-240388', 'FTKC50UVMV', '2023-09-05', '2023-12-20',
              '[{"Name": "Capacity", "Value": "18,000 BTU"}, {"Name": "Refrigerant", "Value": "R32"}]'),
             ('Passenger elevator 1 (#EV-01)',      'ME-NX-16-0071', 'NEXIEZ-MRL', '2015-11-20', '2016-03-01',
              '[{"Name": "Load", "Value": "1,000 kg / 13 persons"}, {"Name": "Speed", "Value": "1.75 m/s"}, {"Name": "Stops", "Value": "14"}]'),
             ('Water heater Ariston 30L (#WH-G1)',  'AR-30-181204', 'SL2 30 RS', '2021-03-15', '2021-06-10',
              '[{"Name": "Volume", "Value": "30 L"}, {"Name": "Power", "Value": "2.5 kW"}]')) AS d(name, serial, model, made, installed, specs)
WHERE a.name = d.name AND a.serial_number IS NULL;

-- ---------------------------------------------------------------------------
-- staff_building_assignments, manager_building_assignments  (owner: Huy — F1)
-- is_primary marks the main one: one per building, and a staff member is the primary of one building only. Nobody is
-- replaced by the seed.
-- ---------------------------------------------------------------------------
INSERT INTO staff_building_assignments (staff_id, building_id, is_primary)
SELECT a.id, b.id,
       s.is_primary AND NOT EXISTS (SELECT 1 FROM staff_building_assignments x WHERE x.is_primary AND (x.building_id = b.id OR x.staff_id = a.id))
FROM (VALUES ('staff', 'SmartMaint Tower A', true),
             ('tuan',  'Riverside Office B', true),
             ('tuan',  'SmartMaint Tower A', false),
             ('dat',   'Riverside Office B', false)) AS s(username, building, is_primary)
JOIN accounts a ON a.username = s.username
JOIN buildings b ON b.name = s.building AND b.deleted_at IS NULL
ON CONFLICT (staff_id, building_id) DO NOTHING;

INSERT INTO manager_building_assignments (manager_id, building_id)
SELECT a.id, b.id
FROM accounts a CROSS JOIN buildings b
WHERE a.username = 'manager'
ON CONFLICT (manager_id, building_id) DO NOTHING;

-- ---------------------------------------------------------------------------
-- priority_levels, case_categories  (owner: Trí — F3 core; categories come from F1 later)
-- sla_hours is wall-clock for now (office-hour counting: BR-08, O04).
-- ---------------------------------------------------------------------------
INSERT INTO priority_levels (code, name, description, sla_hours)
VALUES ('emergency', 'Emergency', 'Danger to people or the building; handled by F4', 2),
       ('high',      'High',      'A whole room or service is down',                  8),
       ('normal',    'Normal',    'Something is broken but work can go on',          24),
       ('low',       'Low',       'Cosmetic or can wait',                            72)
ON CONFLICT (code) DO NOTHING;

INSERT INTO case_categories (group_name, name)
VALUES ('Electrical',        'Power outage in one area'),
       ('Electrical',        'Power outage in the whole building'),
       ('Electrical',        'Socket or switch not working'),
       ('Electrical',        'Breaker keeps tripping'),
       ('Electrical',        'Light not working'),
       ('Water',             'Leaking pipe or tap'),
       ('Water',             'Burst pipe or flooding'),
       ('Water',             'Clogged drain'),
       ('Water',             'Toilet not flushing'),
       ('Air conditioning',  'Not cooling'),
       ('Air conditioning',  'Water dripping from unit'),
       ('Elevator',          'Person stuck in elevator'),
       ('Elevator',          'Elevator out of service'),
       ('Doors and locks',   'Door or lock broken'),
       ('Ceiling and walls', 'Water stain on ceiling'),
       ('Ceiling and walls', 'Tenant fit-out damage (partition, ceiling)'),
       ('Fire safety',       'False fire alarm'),
       -- Leader 09/12: for a fault not in the list; the customer describes it and the staff may change it on approval.
       ('Other',             'Other')
ON CONFLICT (group_name, name) DO NOTHING;

-- Faults that belong to one asset type; the others apply to every asset type.
UPDATE case_categories c
SET asset_type_id = t.id
FROM (VALUES
    ('Air conditioning', 'Not cooling',              'AC-SPLIT'),
    ('Air conditioning', 'Water dripping from unit', 'AC-SPLIT'),
    ('Elevator',         'Person stuck in elevator', 'ELEVATOR'),
    ('Elevator',         'Elevator out of service',  'ELEVATOR'),
    ('Electrical',       'Light not working',        'LIGHT'),
    ('Electrical',       'Breaker keeps tripping',   'DB')
) AS m(grp, name, code)
JOIN asset_types t ON t.code = m.code
WHERE c.group_name = m.grp AND c.name = m.name AND c.asset_type_id IS NULL;

-- ---------------------------------------------------------------------------
-- cases, case_status_history, case_tasks, costs  (owner: Trí — F3)
-- Demo cases at different points of the road. Each case is built from the canonical F3 path up to its target status:
--   pending -> approved -> accepted -> in_progress -> completed -> closed   ("rejected" branches off pending).
-- Meeting 07/11: the technician is named on approval (no "assigned" status) and every approved case has a planned window
-- and a task; the work clock runs while in progress; completing adds the labour line (hours × the technician's rate).
-- Every case is about an asset of its room (Outscope 23), and the customer chose the urgency.
-- A case is skipped when one with the same title already exists, so the file can run again.
-- ---------------------------------------------------------------------------
DO $$
DECLARE
    r        record;
    path     text[] := ARRAY['pending', 'approved', 'accepted', 'in_progress', 'completed', 'closed'];
    n        int;
    i        int;
    cid      bigint;
    cat_id   bigint;
    prio     record;
    ast      record;
    cust_id  bigint;
    stf_id   bigint;
    tech     record;
    t0       timestamptz;
    t_start  timestamptz;
    t_done   timestamptz;
    t_close  timestamptz;
    t_plan   timestamptz;
    step_at  timestamptz;
    worked   numeric(6, 2);
    who      bigint;
BEGIN
    FOR r IN
        SELECT * FROM (VALUES
            ('Air conditioner blows warm air', 'The AC in our office has been running since 8am but the room is still 30°C. No error light on the unit.',
             'Air conditioning', 'Not cooling', 'normal', 'Split AC Daikin 2HP (#AC-501)', 'customer', NULL::text, 'pending', 2, NULL::int),
            ('Two lights out in corridor 5', 'The two ceiling lights near the fire exit are off. The corridor is dark at night.',
             'Electrical', 'Light not working', 'low', 'LED panel lights, corridor 5 (#LT-C5-LOT)', 'bao', NULL::text, 'pending', 5, NULL::int),
            ('Room 301 has no power', 'All sockets and lights in room 301 are off since this morning.',
             'Electrical', 'Power outage in one area', 'high', 'Distribution board DB-B3 (#EL-B3)', 'hoa', NULL::text, 'pending', 1, NULL::int),
            ('Water leaking under the washbasin', 'Water is dripping from the pipe under the second washbasin, the floor is wet.',
             'Water', 'Leaking pipe or tap', 'normal', 'Washbasin 2 (#WB-G2)', 'bao', 'long', 'approved', 7, NULL::int),
            ('Socket next to the printer is dead', 'The double socket on the left wall gives no power. Other sockets are fine.',
             'Electrical', 'Socket or switch not working', 'normal', 'Distribution board DB-12 (#EL-12)', 'lan', 'technician', 'approved', 9, NULL::int),
            ('AC dripping water on the desk', 'Water drips from the indoor unit onto the desk below every few minutes.',
             'Air conditioning', 'Water dripping from unit', 'normal', 'Split AC Panasonic 1.5HP (#AC-502)', 'bao', 'technician', 'in_progress', 22, 3),
            ('Toilet in restroom G keeps running', 'The toilet in the second stall does not stop filling after flushing.',
             'Water', 'Toilet not flushing', 'normal', 'Toilet, second stall (#WC-G2)', 'bao', 'long', 'in_progress', 40, 30),
            ('Breaker trips when the kettle is on', 'The pantry breaker trips every time we use the kettle and the microwave together.',
             'Electrical', 'Breaker keeps tripping', 'normal', 'Distribution board DB-12 (#EL-12)', 'lan', 'duc', 'completed', 30, 8),
            ('Meeting room door does not lock', 'The key turns but the latch does not move.',
             'Doors and locks', 'Door or lock broken', 'normal', 'Door lock (#DL-M12)', 'customer', 'long', 'closed', 120, 100),
            ('Ceiling panel flickering', 'The LED panel above my desk flickers all day.',
             'Electrical', 'Light not working', 'low', 'LED ceiling panel (#LT-501)', 'customer', 'technician', 'closed', 200, 180),
            ('Something is broken', 'Please check.',
             'Water', 'Clogged drain', 'normal', 'Split AC Daikin 2HP (#AC-501)', 'customer', NULL::text, 'rejected', 90, NULL::int)
        ) AS t(title, descr, grp, typ, urgency, asset, cust_username, tech_username, target, submitted_h, started_h)
    LOOP
        CONTINUE WHEN EXISTS (SELECT 1 FROM cases WHERE title = r.title);

        SELECT c.id INTO cat_id FROM case_categories c WHERE c.group_name = r.grp AND c.name = r.typ;
        SELECT p.id, p.sla_hours INTO prio FROM priority_levels p WHERE p.code = r.urgency;
        SELECT a.id, a.room_id, fl.building_id INTO ast
        FROM assets a JOIN rooms rm ON rm.id = a.room_id JOIN floors fl ON fl.id = rm.floor_id
        WHERE a.name = r.asset AND a.retired_at IS NULL;
        -- The demo asset was renamed, moved out or retired on this database: nothing to report about.
        CONTINUE WHEN ast.id IS NULL;

        SELECT id INTO cust_id FROM accounts WHERE username = r.cust_username;
        SELECT a.id, a.full_name, t.hourly_rate INTO tech
        FROM accounts a JOIN technicians t ON t.id = a.id WHERE a.username = r.tech_username;
        SELECT staff_id INTO stf_id FROM staff_building_assignments WHERE building_id = ast.building_id ORDER BY is_primary DESC, staff_id LIMIT 1;

        n := CASE WHEN r.target = 'rejected' THEN 1 ELSE array_position(path, r.target) END;
        t0 := now() - make_interval(hours => r.submitted_h);
        t_start := CASE WHEN n >= 4 THEN now() - make_interval(hours => r.started_h) END;
        t_done := CASE WHEN n >= 5 THEN t_start + interval '4 hours' END;
        t_close := CASE WHEN n >= 6 THEN t_done + interval '2 hours' END;
        t_plan := CASE WHEN n >= 2 THEN COALESCE(t_start, now() + interval '2 hours') END;
        worked := CASE WHEN n >= 5 THEN round(extract(epoch FROM t_done - t_start)::numeric / 3600, 2) END;

        INSERT INTO cases (requesting_customer_id, room_id, asset_id, category_id, title, description, status_id, priority_level_id,
                           staff_id, assigned_technician_id, submitted_at, planned_start_at, planned_end_at, started_at, due_at,
                           completed_at, closed_at, clock_started_at, actual_completion_hours)
        VALUES (cust_id, ast.room_id, ast.id, cat_id, r.title, r.descr,
                (SELECT id FROM case_statuses WHERE name = r.target),
                prio.id,
                CASE WHEN n >= 2 OR r.target = 'rejected' THEN stf_id END,
                CASE WHEN n >= 2 THEN tech.id END,
                t0, t_plan, t_plan + interval '2 hours', t_start, t_start + make_interval(hours => prio.sla_hours),
                t_done, t_close, CASE WHEN r.target = 'in_progress' THEN t_start END, worked)
        RETURNING id INTO cid;

        -- status history: one row per step of the path (who: customer, staff or technician; when: spread between submit and now)
        FOR i IN 1..n LOOP
            who := CASE WHEN i = 1 THEN cust_id WHEN i IN (2, 6) THEN stf_id ELSE tech.id END;
            step_at := CASE
                WHEN i = 1 THEN t0
                WHEN i = 4 THEN t_start
                WHEN i = 5 THEN t_done
                WHEN i = 6 THEN t_close
                ELSE t0 + make_interval(hours => i - 1) END;
            INSERT INTO case_status_history (case_id, new_status_id, changed_by_id, reason, changed_at)
            VALUES (cid, (SELECT id FROM case_statuses WHERE name = path[i]), who,
                    CASE WHEN i = 2 THEN 'Assigned to ' || tech.full_name || '.' END, step_at);
        END LOOP;

        -- every approved case has a task (the case itself); done by the technician once the work is completed
        IF n >= 2 THEN
            INSERT INTO case_tasks (case_id, name, status_id, done_by, done_at)
            VALUES (cid, r.title, CASE WHEN n >= 5 THEN 2 ELSE 1 END, CASE WHEN n >= 5 THEN 'technician' END, t_done);
        END IF;

        IF n >= 5 THEN
            INSERT INTO costs (case_id, kind, name, description, amount)
            VALUES (cid, 'labour', 'Labour', tech.full_name || ': ' || trim_scale(worked) || ' h × ' || to_char(tech.hourly_rate, 'FM999,999,999') || ' VND',
                    round(worked * tech.hourly_rate, 0));
        END IF;

        IF r.target = 'rejected' THEN
            INSERT INTO case_status_history (case_id, new_status_id, changed_by_id, reason, changed_at)
            VALUES (cid, (SELECT id FROM case_statuses WHERE name = 'rejected'), stf_id,
                    'Missing information: which drain, and where? Please add a photo.', t0 + interval '2 hours');
        END IF;
    END LOOP;
END
$$;

-- Council 21/12: a case on a lot records how many of its items broke.
UPDATE cases c SET affected_quantity = 2
FROM assets a
WHERE a.id = c.asset_id AND c.title = 'Two lights out in corridor 5' AND a.quantity >= 2 AND c.affected_quantity IS NULL;

-- ---------------------------------------------------------------------------
-- case_checklists, checklist_tasks, maintenance plans  (owner: Trí — F2)
-- One running plan (Tower A air conditioners, monthly, first due in 2 days so the generator job makes the work
-- orders on the first run) and one plan waiting for the manager's approval. Each trigger is for one asset type.
-- ---------------------------------------------------------------------------
INSERT INTO case_checklists (name, description)
VALUES ('Split AC monthly service', 'Cleaning and checks for split air conditioners.'),
       ('Water heater quarterly check', 'Safety checks for electric water heaters.')
ON CONFLICT (name) DO NOTHING;

INSERT INTO checklist_tasks (checklist_id, name)
SELECT cl.id, t.name
FROM (VALUES ('Split AC monthly service', 'Clean the air filters'),
             ('Split AC monthly service', 'Check the drain pipe is not blocked'),
             ('Split AC monthly service', 'Measure the outlet air temperature (below 16 °C)'),
             ('Split AC monthly service', 'Check the remote control and the display'),
             ('Water heater quarterly check', 'Test the earth leakage breaker (ELCB)'),
             ('Water heater quarterly check', 'Check for leaks at the inlet and outlet'),
             ('Water heater quarterly check', 'Check the thermostat cuts off')) AS t(checklist, name)
JOIN case_checklists cl ON cl.name = t.checklist
WHERE NOT EXISTS (SELECT 1 FROM checklist_tasks x WHERE x.checklist_id = cl.id AND x.name = t.name);

DO $$
DECLARE
    stf     bigint := (SELECT id FROM accounts WHERE username = 'staff');
    mgr     bigint := (SELECT id FROM accounts WHERE username = 'manager');
    tech    bigint := (SELECT id FROM accounts WHERE username = 'technician');
    first_day date := CURRENT_DATE;
    last_day  date := CURRENT_DATE + 365;
    new_plan bigint;
    det_id  bigint;
BEGIN
    -- Running plan for one year with two triggers (decision 21, like UpKeep): each has its own checklist, urgency and
    -- hours, and each asset row its own first day, last day and technician. Room 501's AC every month, room 502's AC every
    -- 3 months. Work orders are made 3 days ahead.
    IF NOT EXISTS (SELECT 1 FROM maintenance_triggers d JOIN case_checklists c ON c.id = d.checklist_id
                   WHERE c.name = 'Split AC monthly service') THEN
        INSERT INTO maintenance_plans (name, description, start_date, end_date, staff_id, approving_manager_id, status_id)
        VALUES ('Split AC service · Tower A', 'Ask the tenant before entering the office; bring spare filters.',
                first_day, last_day, stf, mgr, (SELECT id FROM trigger_statuses WHERE name = 'active'))
        RETURNING id INTO new_plan;

        INSERT INTO maintenance_triggers (plan_id, asset_type_id, checklist_id, estimated_hours, priority_level_id,
                                          frequency, frequency_type_id, lead_days)
        VALUES (new_plan, (SELECT id FROM asset_types WHERE code = 'AC-SPLIT'),
                (SELECT id FROM case_checklists WHERE name = 'Split AC monthly service'), 1.5,
                (SELECT id FROM priority_levels WHERE code = 'normal'),
                1, (SELECT id FROM frequency_types WHERE name = 'month'), 3)
        RETURNING id INTO det_id;
        INSERT INTO maintenance_work_order_assets (trigger_id, asset_id, technician_id, start_time, end_time)
        SELECT det_id, a.id, tech, first_day + 2, last_day
        FROM assets a WHERE a.name = 'Split AC Daikin 2HP (#AC-501)' AND a.retired_at IS NULL;

        INSERT INTO maintenance_triggers (plan_id, asset_type_id, checklist_id, estimated_hours, priority_level_id,
                                          frequency, frequency_type_id, lead_days)
        VALUES (new_plan, (SELECT id FROM asset_types WHERE code = 'AC-SPLIT'),
                (SELECT id FROM case_checklists WHERE name = 'Split AC monthly service'), 1.5,
                (SELECT id FROM priority_levels WHERE code = 'normal'),
                3, (SELECT id FROM frequency_types WHERE name = 'month'), 3)
        RETURNING id INTO det_id;
        INSERT INTO maintenance_work_order_assets (trigger_id, asset_id, technician_id, start_time, end_time)
        SELECT det_id, a.id, tech, first_day + 10, last_day
        FROM assets a WHERE a.name = 'Split AC Panasonic 1.5HP (#AC-502)' AND a.retired_at IS NULL;
    END IF;

    -- Plan waiting for approval: the Restroom G water heater, every 3 months, no default technician.
    IF NOT EXISTS (SELECT 1 FROM maintenance_triggers d JOIN case_checklists c ON c.id = d.checklist_id
                   WHERE c.name = 'Water heater quarterly check') THEN
        INSERT INTO maintenance_plans (name, start_date, end_date, staff_id, status_id)
        VALUES ('Water heater check · Restroom G', first_day, last_day, stf,
                (SELECT id FROM trigger_statuses WHERE name = 'pending_approval'))
        RETURNING id INTO new_plan;
        INSERT INTO maintenance_triggers (plan_id, asset_type_id, checklist_id, estimated_hours, priority_level_id,
                                          frequency, frequency_type_id, lead_days)
        VALUES (new_plan, (SELECT id FROM asset_types WHERE code = 'HEATER'),
                (SELECT id FROM case_checklists WHERE name = 'Water heater quarterly check'), 1,
                (SELECT id FROM priority_levels WHERE code = 'normal'),
                3, (SELECT id FROM frequency_types WHERE name = 'month'), 3)
        RETURNING id INTO det_id;
        INSERT INTO maintenance_work_order_assets (trigger_id, asset_id, technician_id, start_time, end_time)
        SELECT det_id, a.id, NULL, first_day + 7, last_day
        FROM assets a WHERE a.name = 'Water heater Ariston 30L (#WH-G1)' AND a.retired_at IS NULL;
    END IF;
END
$$;

-- ---------------------------------------------------------------------------
-- asset_change_lists, asset_change_items  (meeting note 18/11: staff draft, manager approves)
-- One list waiting for the Tower A manager: a new room 503 on floor 5 with a new AC in it (the AC line points at the
-- room line by its key), and the warranty of the room 501 AC moved to 2028. Its building is read from its lines.
-- ---------------------------------------------------------------------------
DO $$
DECLARE
    list_id bigint;
BEGIN
    IF NOT EXISTS (SELECT 1 FROM asset_change_lists WHERE title = 'Fit-out of room 503') THEN
        INSERT INTO asset_change_lists (title, note, status, staff_id, submitted_at)
        VALUES ('Fit-out of room 503',
                'The tenant of 503 moved in; the 501 AC warranty was extended by Daikin.', 'pending',
                (SELECT id FROM accounts WHERE username = 'staff'), now())
        RETURNING id INTO list_id;

        -- Council 21/12: the new AC has its install date, so on approval it joins the running AC plan (auto-add) with
        -- its first service one month after it was installed (in a few days, so its work order is made at once).
        INSERT INTO asset_change_items (list_id, position, kind, key, parent_key, floor_id, name,
                                        type_id, manufacturer_id, has_copyright, warranty_end_date, target_label,
                                        serial_number, model, install_date)
        VALUES (list_id, 1, 'add_room', 'n1', NULL,
                (SELECT f.id FROM floors f JOIN buildings b ON b.id = f.building_id
                 WHERE b.name = 'SmartMaint Tower A' AND b.deleted_at IS NULL AND f.floor_number = '5' AND f.deleted_at IS NULL),
                '503', NULL, NULL, NULL, NULL, 'SmartMaint Tower A · Floor 5', NULL, NULL, NULL),
               (list_id, 2, 'add_asset', 'n2', 'n1', NULL, 'Split AC Daikin 1.5HP (#AC-503)',
                (SELECT id FROM asset_types WHERE code = 'AC-SPLIT'), (SELECT id FROM manufacturers WHERE name = 'Daikin'),
                false, DATE '2028-11-30', NULL, 'DK-15HP-250917', 'FTKC35UVMV', CURRENT_DATE - 28);

        -- An edit holds every detail of the asset (an empty one would be cleared), and the asset as the staff saw it.
        INSERT INTO asset_change_items (list_id, position, kind, key, room_id, asset_id, name, type_id, manufacturer_id,
                                        has_copyright, warranty_end_date, target_label, quantity, serial_number, model,
                                        production_date, install_date, photo_path, specs, target_updated_at)
        SELECT list_id, 3, 'edit_asset', 'n3', a.room_id, a.id, a.name, a.type_id, a.manufacturer_id, a.has_copyright,
               DATE '2028-06-30', a.name || ' (SmartMaint Tower A · Floor 5 · 501)', a.quantity, a.serial_number, a.model,
               a.production_date, a.install_date, a.photo_path, a.specs, a.updated_at
        FROM assets a WHERE a.name = 'Split AC Daikin 2HP (#AC-501)' AND a.retired_at IS NULL;
    END IF;
END
$$;

-- ---------------------------------------------------------------------------
-- Emergency cases  (owner: Tùng — F4)
-- One just reported as an emergency: it waits in Pending like every request until the staff approve it (meeting note
-- 18/11). One closed elevator incident, approved by the staff (which starts the 24/7 clock and acknowledges it), ready for
-- a post-incident report.
-- ---------------------------------------------------------------------------
DO $$
DECLARE
    stf   bigint := (SELECT id FROM accounts WHERE username = 'staff');
    bao   bigint := (SELECT id FROM accounts WHERE username = 'bao');
    cust  bigint := (SELECT id FROM accounts WHERE username = 'customer');
    tech  record;
    emerg record;
    ast   record;
    cid   bigint;
    t0    timestamptz;
    t1    timestamptz;
BEGIN
    SELECT id, sla_hours INTO emerg FROM priority_levels WHERE code = 'emergency';
    SELECT a.id, a.full_name, t.hourly_rate INTO tech
    FROM accounts a JOIN technicians t ON t.id = a.id WHERE a.username = 'long';

    SELECT a.id, a.room_id INTO ast FROM assets a WHERE a.name = 'Washbasin 2 (#WB-G2)' AND a.retired_at IS NULL;
    IF ast.id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM cases WHERE title = 'Water pouring from a burst pipe') THEN
        t0 := now() - interval '4 minutes';
        INSERT INTO cases (requesting_customer_id, room_id, asset_id, category_id, title, description, status_id,
                           priority_level_id, submitted_at)
        SELECT bao, ast.room_id, ast.id, c.id, 'Water pouring from a burst pipe',
               'Water is pouring from the wall behind the washbasins and spreading into the corridor.',
               (SELECT id FROM case_statuses WHERE name = 'pending'), emerg.id, t0
        FROM case_categories c
        WHERE c.group_name = 'Water' AND c.name = 'Burst pipe or flooding'
        RETURNING id INTO cid;
        INSERT INTO case_status_history (case_id, new_status_id, changed_by_id, changed_at)
        VALUES (cid, (SELECT id FROM case_statuses WHERE name = 'pending'), bao, t0);
    END IF;

    SELECT a.id, a.room_id INTO ast FROM assets a WHERE a.name = 'Passenger elevator 1 (#EV-01)' AND a.retired_at IS NULL;
    IF ast.id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM cases WHERE title = 'Two people stuck in elevator 1') THEN
        t0 := now() - interval '30 hours';
        t1 := t0 + interval '3 minutes';  -- the staff approved it: the emergency clock starts here
        INSERT INTO cases (requesting_customer_id, room_id, asset_id, category_id, title, description, status_id,
                           priority_level_id, staff_id, assigned_technician_id, submitted_at, emergency_at,
                           acknowledged_at, started_at, due_at, completed_at, closed_at, actual_completion_hours)
        SELECT cust, ast.room_id, ast.id, c.id, 'Two people stuck in elevator 1',
               'The elevator stopped between floor 3 and 4, two people inside, the alarm button works.',
               (SELECT id FROM case_statuses WHERE name = 'closed'), emerg.id, stf, tech.id, t0, t1,
               t1, t0 + interval '20 minutes', t1 + make_interval(hours => emerg.sla_hours),
               t0 + interval '95 minutes', t0 + interval '150 minutes', 1.25
        FROM case_categories c
        WHERE c.group_name = 'Elevator' AND c.name = 'Person stuck in elevator'
        RETURNING id INTO cid;

        INSERT INTO case_status_history (case_id, new_status_id, changed_by_id, event_type, reason, changed_at)
        SELECT cid, (SELECT id FROM case_statuses WHERE name = s.status), s.who, s.event_type, s.reason, t0 + s.after
        FROM (VALUES
            ('pending',     cust,    'status_change',   NULL,                                                       interval '0 minutes'),
            ('approved',    stf,     'status_change',   'Assigned to ' || tech.full_name || '. Handed over to the emergency flow.', interval '3 minutes'),
            ('approved',    stf,     'log_third_party', 'Third party called: Elevator contractor, 0901 234 567, on site in 30 min.', interval '4 minutes'),
            ('accepted',    tech.id, 'status_change',   NULL,                                                       interval '8 minutes'),
            ('in_progress', tech.id, 'status_change',   NULL,                                                       interval '20 minutes'),
            ('completed',   tech.id, 'status_change',   NULL,                                                       interval '95 minutes'),
            ('closed',      stf,     'status_change',   NULL,                                                       interval '150 minutes')
        ) AS s(status, who, event_type, reason, after);

        INSERT INTO case_tasks (case_id, name, status_id, done_by, done_at)
        VALUES (cid, 'Two people stuck in elevator 1', 2, 'technician', t0 + interval '95 minutes');
        INSERT INTO costs (case_id, kind, name, description, amount)
        VALUES (cid, 'labour', 'Labour', tech.full_name || ': 1.25 h × ' || to_char(tech.hourly_rate, 'FM999,999,999') || ' VND',
                round(1.25 * tech.hourly_rate, 0));
    END IF;
END
$$;

-- ---------------------------------------------------------------------------
-- Repair or replace  (owner: Hùng — F5)
-- The Panasonic AC of room 502 (warranty over) with a third repair in 12 months that the technician cannot finish: it
-- waits for the staff's decision with the request for an outside party (its photo is missing: the seed has no files).
-- ---------------------------------------------------------------------------
DO $$
DECLARE
    stf    bigint := (SELECT id FROM accounts WHERE username = 'staff');
    bao    bigint := (SELECT id FROM accounts WHERE username = 'bao');
    tech   record;
    ac     record;
    prio   record;
    cat_id bigint := (SELECT id FROM case_categories WHERE group_name = 'Air conditioning' AND name = 'Not cooling');
    cid    bigint;
    t0     timestamptz;
BEGIN
    SELECT a.id, a.room_id INTO ac FROM assets a WHERE a.name = 'Split AC Panasonic 1.5HP (#AC-502)' AND a.retired_at IS NULL;
    SELECT p.id, p.sla_hours INTO prio FROM priority_levels p WHERE p.code = 'normal';
    SELECT a.id, a.full_name, t.hourly_rate INTO tech
    FROM accounts a JOIN technicians t ON t.id = a.id WHERE a.username = 'technician';

    IF ac.id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM cases WHERE title = 'AC in 502 stopped cooling again') THEN
        t0 := now() - interval '70 days';
        INSERT INTO cases (requesting_customer_id, room_id, asset_id, category_id, title, description, status_id,
                           priority_level_id, staff_id, assigned_technician_id, submitted_at, planned_start_at, planned_end_at,
                           started_at, due_at, completed_at, closed_at, actual_completion_hours)
        VALUES (bao, ac.room_id, ac.id, cat_id, 'AC in 502 stopped cooling again', 'The AC blows air but it is not cold.',
                (SELECT id FROM case_statuses WHERE name = 'closed'), prio.id, stf, tech.id,
                t0, t0 + interval '3 hours', t0 + interval '5 hours',
                t0 + interval '3 hours', t0 + interval '3 hours' + make_interval(hours => prio.sla_hours),
                t0 + interval '5 hours', t0 + interval '1 day', 2)
        RETURNING id INTO cid;
        INSERT INTO case_status_history (case_id, new_status_id, changed_by_id, reason, changed_at)
        SELECT cid, (SELECT id FROM case_statuses WHERE name = s.status), s.who, s.reason, t0 + s.after
        FROM (VALUES ('pending', bao, NULL, interval '0 hours'),
                     ('approved', stf, 'Assigned to ' || tech.full_name || '.', interval '1 hour'),
                     ('accepted', tech.id, NULL, interval '2 hours'), ('in_progress', tech.id, NULL, interval '3 hours'),
                     ('completed', tech.id, NULL, interval '5 hours'), ('closed', stf, NULL, interval '1 day')) AS s(status, who, reason, after);
        INSERT INTO case_tasks (case_id, name, status_id, done_by, done_at)
        VALUES (cid, 'AC in 502 stopped cooling again', 2, 'technician', t0 + interval '5 hours');
        INSERT INTO costs (case_id, kind, name, description, amount)
        VALUES (cid, 'labour', 'Labour', tech.full_name || ': 2 h × ' || to_char(tech.hourly_rate, 'FM999,999,999') || ' VND',
                round(2 * tech.hourly_rate, 0));
    END IF;

    IF ac.id IS NOT NULL AND NOT EXISTS (SELECT 1 FROM cases WHERE title = 'AC in 502 is loud and shuts down') THEN
        t0 := now() - interval '20 hours';
        INSERT INTO cases (requesting_customer_id, room_id, asset_id, category_id, title, description, status_id,
                           priority_level_id, staff_id, assigned_technician_id, submitted_at, planned_start_at, planned_end_at,
                           started_at, due_at, actual_completion_hours, hold_reason)
        VALUES (bao, ac.room_id, ac.id, cat_id, 'AC in 502 is loud and shuts down',
                'The outdoor unit makes a loud grinding noise and the AC switches itself off after ten minutes.',
                (SELECT id FROM case_statuses WHERE name = 'on_hold'), prio.id, stf, tech.id,
                t0, t0 + interval '2 hours', t0 + interval '4 hours',
                t0 + interval '2 hours', t0 + interval '2 hours' + make_interval(hours => prio.sla_hours), 1,
                'waiting_staff_decision')
        RETURNING id INTO cid;
        INSERT INTO case_outside_requests (case_id, requested_by_id, description, reason, requested_at)
        VALUES (cid, tech.id,
                'Compressor bearing is worn; the unit trips on overload after 10 minutes. Gas pressure is fine.',
                'Needs a new compressor and a gas refill: a job for the maker or an AC contractor.', t0 + interval '3 hours');
        INSERT INTO case_status_history (case_id, new_status_id, changed_by_id, event_type, reason, changed_at)
        SELECT cid, (SELECT id FROM case_statuses WHERE name = s.status), s.who,
               CASE WHEN s.status = 'on_hold' THEN 'outside_requested' ELSE 'status_change' END, s.reason, t0 + s.after
        FROM (VALUES ('pending', bao, NULL, interval '0 hours'),
                     ('approved', stf, 'Assigned to ' || tech.full_name || '.', interval '30 minutes'),
                     ('accepted', tech.id, NULL, interval '1 hour'), ('in_progress', tech.id, NULL, interval '2 hours'),
                     ('on_hold', tech.id, 'Needs the staff''s decision: Needs a new compressor and a gas refill: a job for the maker or an AC contractor.', interval '3 hours')
        ) AS s(status, who, reason, after);
        INSERT INTO case_tasks (case_id, name, status_id) VALUES (cid, 'AC in 502 is loud and shuts down', 1);
    END IF;
END
$$;

-- Dates: a case is created before anything happens to it. The seed backdates history, plans and deadlines but inserts
-- the case at now(), so move created_at back to the earliest moment the case already has.
UPDATE cases c SET created_at = x.t
FROM (SELECT c.id, LEAST(c.created_at, (SELECT min(h.changed_at) FROM case_status_history h WHERE h.case_id = c.id),
             c.planned_start_at - interval '1 hour', c.due_at - interval '1 hour', c.started_at, c.completed_at, c.closed_at) AS t
      FROM cases c) x
WHERE x.id = c.id AND x.t < c.created_at;

-- The forms work in whole minutes, so the seeded planned times do too.
UPDATE cases SET planned_start_at = date_trunc('minute', planned_start_at), planned_end_at = date_trunc('minute', planned_end_at)
WHERE planned_start_at <> date_trunc('minute', planned_start_at) OR planned_end_at <> date_trunc('minute', planned_end_at);
