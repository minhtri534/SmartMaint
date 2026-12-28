CREATE TABLE IF NOT EXISTS __ef_migrations_history (
    migration_id character varying(150) NOT NULL,
    product_version character varying(32) NOT NULL,
    CONSTRAINT pk___ef_migrations_history PRIMARY KEY (migration_id)
);

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE asset_categories (
        id bigint GENERATED ALWAYS AS IDENTITY,
        code character varying(20) NOT NULL,
        category_name character varying(100) NOT NULL,
        description character varying(300),
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_asset_categories PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE buildings (
        id bigint GENERATED ALWAYS AS IDENTITY,
        name character varying(100) NOT NULL,
        address character varying(200),
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_buildings PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE case_statuses (
        id bigint NOT NULL,
        name character varying(50) NOT NULL,
        CONSTRAINT pk_case_statuses PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE manufacturers (
        id bigint GENERATED ALWAYS AS IDENTITY,
        name character varying(100) NOT NULL,
        phone_number character varying(20),
        email character varying(254),
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_manufacturers PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE priority_levels (
        id bigint GENERATED ALWAYS AS IDENTITY,
        code character varying(32) NOT NULL,
        name character varying(50) NOT NULL,
        description character varying(300),
        sla_hours integer NOT NULL,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_priority_levels PRIMARY KEY (id),
        CONSTRAINT ck_priority_levels_code CHECK (code IN ('emergency', 'high', 'normal', 'low')),
        CONSTRAINT ck_priority_levels_sla_hours CHECK (sla_hours > 0)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE roles (
        id bigint NOT NULL,
        name character varying(50) NOT NULL,
        CONSTRAINT pk_roles PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE specialties (
        id bigint GENERATED ALWAYS AS IDENTITY,
        name character varying(60) NOT NULL,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_specialties PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE asset_types (
        id bigint GENERATED ALWAYS AS IDENTITY,
        category_id bigint NOT NULL,
        code character varying(20) NOT NULL,
        name character varying(100) NOT NULL,
        description character varying(300),
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_asset_types PRIMARY KEY (id),
        CONSTRAINT fk_asset_types_asset_categories_category_id FOREIGN KEY (category_id) REFERENCES asset_categories (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE floors (
        id bigint GENERATED ALWAYS AS IDENTITY,
        building_id bigint NOT NULL,
        floor_number character varying(10) NOT NULL,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_floors PRIMARY KEY (id),
        CONSTRAINT fk_floors_buildings_building_id FOREIGN KEY (building_id) REFERENCES buildings (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE case_categories (
        id bigint GENERATED ALWAYS AS IDENTITY,
        group_name character varying(60) NOT NULL,
        name character varying(100) NOT NULL,
        description character varying(300),
        is_emergency boolean NOT NULL,
        default_priority_id bigint NOT NULL,
        default_cost_bearer character varying(32) NOT NULL,
        photo_required boolean NOT NULL,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_case_categories PRIMARY KEY (id),
        CONSTRAINT ck_case_categories_default_cost_bearer CHECK (default_cost_bearer IN ('building', 'customer')),
        CONSTRAINT fk_case_categories_priority_levels_default_priority_id FOREIGN KEY (default_priority_id) REFERENCES priority_levels (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE accounts (
        id bigint GENERATED ALWAYS AS IDENTITY,
        username character varying(50) NOT NULL,
        password_hash character varying(256) NOT NULL,
        phone_number character varying(20),
        role_id bigint NOT NULL,
        full_name character varying(100) NOT NULL,
        email character varying(254),
        status character varying(32) NOT NULL,
        must_change_password boolean NOT NULL,
        failed_login_count integer NOT NULL,
        locked_until timestamp with time zone,
        last_login_at timestamp with time zone,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT "PK_accounts" PRIMARY KEY (id),
        CONSTRAINT ck_accounts_failed_login_count CHECK (failed_login_count >= 0),
        CONSTRAINT ck_accounts_status CHECK (status IN ('active', 'deactivated')),
        CONSTRAINT fk_accounts_roles_role_id FOREIGN KEY (role_id) REFERENCES roles (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE rooms (
        id bigint GENERATED ALWAYS AS IDENTITY,
        floor_id bigint NOT NULL,
        room_number character varying(50) NOT NULL,
        is_common_area boolean NOT NULL,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_rooms PRIMARY KEY (id),
        CONSTRAINT fk_rooms_floors_floor_id FOREIGN KEY (floor_id) REFERENCES floors (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE admins (
        id bigint NOT NULL,
        CONSTRAINT "PK_admins" PRIMARY KEY (id),
        CONSTRAINT fk_admins_accounts_id FOREIGN KEY (id) REFERENCES accounts (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE managers (
        id bigint NOT NULL,
        CONSTRAINT "PK_managers" PRIMARY KEY (id),
        CONSTRAINT fk_managers_accounts_id FOREIGN KEY (id) REFERENCES accounts (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE staff (
        id bigint NOT NULL,
        CONSTRAINT "PK_staff" PRIMARY KEY (id),
        CONSTRAINT fk_staff_accounts_id FOREIGN KEY (id) REFERENCES accounts (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE technicians (
        id bigint NOT NULL,
        hourly_rate numeric(12,2),
        CONSTRAINT "PK_technicians" PRIMARY KEY (id),
        CONSTRAINT ck_technicians_hourly_rate CHECK (hourly_rate IS NULL OR hourly_rate >= 0),
        CONSTRAINT fk_technicians_accounts_id FOREIGN KEY (id) REFERENCES accounts (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE assets (
        id bigint GENERATED ALWAYS AS IDENTITY,
        name character varying(150) NOT NULL,
        room_id bigint NOT NULL,
        type_id bigint NOT NULL,
        manufacturer_id bigint,
        has_copyright boolean NOT NULL,
        warranty_end_date date,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_assets PRIMARY KEY (id),
        CONSTRAINT fk_assets_asset_types_type_id FOREIGN KEY (type_id) REFERENCES asset_types (id) ON DELETE RESTRICT,
        CONSTRAINT fk_assets_manufacturers_manufacturer_id FOREIGN KEY (manufacturer_id) REFERENCES manufacturers (id) ON DELETE RESTRICT,
        CONSTRAINT fk_assets_rooms_room_id FOREIGN KEY (room_id) REFERENCES rooms (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE customers (
        id bigint NOT NULL,
        room_id bigint NOT NULL,
        CONSTRAINT "PK_customers" PRIMARY KEY (id),
        CONSTRAINT fk_customers_accounts_id FOREIGN KEY (id) REFERENCES accounts (id) ON DELETE CASCADE,
        CONSTRAINT fk_customers_rooms_room_id FOREIGN KEY (room_id) REFERENCES rooms (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE manager_building_assignments (
        manager_id bigint NOT NULL,
        building_id bigint NOT NULL,
        CONSTRAINT pk_manager_building_assignments PRIMARY KEY (manager_id, building_id),
        CONSTRAINT fk_manager_building_assignments_buildings_building_id FOREIGN KEY (building_id) REFERENCES buildings (id) ON DELETE RESTRICT,
        CONSTRAINT fk_manager_building_assignments_managers_manager_id FOREIGN KEY (manager_id) REFERENCES managers (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE staff_building_assignments (
        staff_id bigint NOT NULL,
        building_id bigint NOT NULL,
        is_primary boolean NOT NULL,
        CONSTRAINT pk_staff_building_assignments PRIMARY KEY (staff_id, building_id),
        CONSTRAINT fk_staff_building_assignments_buildings_building_id FOREIGN KEY (building_id) REFERENCES buildings (id) ON DELETE RESTRICT,
        CONSTRAINT fk_staff_building_assignments_staff_staff_id FOREIGN KEY (staff_id) REFERENCES staff (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE technician_specialties (
        technician_id bigint NOT NULL,
        specialty_id bigint NOT NULL,
        CONSTRAINT pk_technician_specialties PRIMARY KEY (technician_id, specialty_id),
        CONSTRAINT fk_technician_specialties_specialties_specialty_id FOREIGN KEY (specialty_id) REFERENCES specialties (id) ON DELETE RESTRICT,
        CONSTRAINT fk_technician_specialties_technicians_technician_id FOREIGN KEY (technician_id) REFERENCES technicians (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE cases (
        id bigint GENERATED ALWAYS AS IDENTITY,
        requesting_customer_id bigint,
        room_id bigint NOT NULL,
        asset_id bigint,
        category_id bigint NOT NULL,
        title character varying(120) NOT NULL,
        description character varying(2000) NOT NULL,
        status_id bigint NOT NULL,
        priority_level_id bigint NOT NULL,
        cost_bearer character varying(32) NOT NULL,
        staff_id bigint,
        assigned_technician_id bigint,
        submitted_at timestamp with time zone NOT NULL,
        started_at timestamp with time zone,
        due_at timestamp with time zone,
        completed_at timestamp with time zone,
        closed_at timestamp with time zone,
        estimated_completion_hours numeric(6,2),
        actual_completion_hours numeric(6,2),
        outsourced_at timestamp with time zone,
        root_cause character varying(1000),
        parts_used character varying(500),
        hold_reason character varying(32),
        hold_until date,
        rating_stars integer,
        rating_comment character varying(500),
        rated_at timestamp with time zone,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_cases PRIMARY KEY (id),
        CONSTRAINT ck_cases_actual_completion_hours CHECK (actual_completion_hours IS NULL OR actual_completion_hours > 0),
        CONSTRAINT ck_cases_cost_bearer CHECK (cost_bearer IN ('building', 'customer')),
        CONSTRAINT ck_cases_estimated_completion_hours CHECK (estimated_completion_hours IS NULL OR estimated_completion_hours > 0),
        CONSTRAINT ck_cases_hold_reason CHECK (hold_reason IN ('waiting_parts', 'waiting_customer', 'waiting_staff_decision', 'waiting_third_party')),
        CONSTRAINT ck_cases_rating_stars CHECK (rating_stars IS NULL OR rating_stars BETWEEN 1 AND 5),
        CONSTRAINT fk_cases_assets_asset_id FOREIGN KEY (asset_id) REFERENCES assets (id) ON DELETE RESTRICT,
        CONSTRAINT fk_cases_case_categories_category_id FOREIGN KEY (category_id) REFERENCES case_categories (id) ON DELETE RESTRICT,
        CONSTRAINT fk_cases_case_statuses_status_id FOREIGN KEY (status_id) REFERENCES case_statuses (id) ON DELETE RESTRICT,
        CONSTRAINT fk_cases_customers_requesting_customer_id FOREIGN KEY (requesting_customer_id) REFERENCES customers (id) ON DELETE RESTRICT,
        CONSTRAINT fk_cases_priority_levels_priority_level_id FOREIGN KEY (priority_level_id) REFERENCES priority_levels (id) ON DELETE RESTRICT,
        CONSTRAINT fk_cases_rooms_room_id FOREIGN KEY (room_id) REFERENCES rooms (id) ON DELETE RESTRICT,
        CONSTRAINT fk_cases_staff_staff_id FOREIGN KEY (staff_id) REFERENCES staff (id) ON DELETE RESTRICT,
        CONSTRAINT fk_cases_technicians_assigned_technician_id FOREIGN KEY (assigned_technician_id) REFERENCES technicians (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE case_images (
        id bigint GENERATED ALWAYS AS IDENTITY,
        case_id bigint NOT NULL,
        kind character varying(32) NOT NULL,
        image character varying(300) NOT NULL,
        notes character varying(500),
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_case_images PRIMARY KEY (id),
        CONSTRAINT ck_case_images_kind CHECK (kind IN ('report', 'before', 'after')),
        CONSTRAINT fk_case_images_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE case_status_history (
        id bigint GENERATED ALWAYS AS IDENTITY,
        case_id bigint NOT NULL,
        new_status_id bigint NOT NULL,
        changed_at timestamp with time zone NOT NULL,
        changed_by_id bigint NOT NULL,
        reason character varying(600),
        CONSTRAINT pk_case_status_history PRIMARY KEY (id),
        CONSTRAINT fk_case_status_history_accounts_changed_by_id FOREIGN KEY (changed_by_id) REFERENCES accounts (id) ON DELETE RESTRICT,
        CONSTRAINT fk_case_status_history_case_statuses_new_status_id FOREIGN KEY (new_status_id) REFERENCES case_statuses (id) ON DELETE RESTRICT,
        CONSTRAINT fk_case_status_history_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE TABLE technician_rejections (
        technician_id bigint NOT NULL,
        case_id bigint NOT NULL,
        rejected_at timestamp with time zone NOT NULL,
        reason character varying(600) NOT NULL,
        CONSTRAINT pk_technician_rejections PRIMARY KEY (case_id, technician_id, rejected_at),
        CONSTRAINT fk_technician_rejections_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE,
        CONSTRAINT fk_technician_rejections_technicians_technician_id FOREIGN KEY (technician_id) REFERENCES technicians (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    INSERT INTO case_statuses (id, name)
    VALUES (1, 'pending');
    INSERT INTO case_statuses (id, name)
    VALUES (2, 'approved');
    INSERT INTO case_statuses (id, name)
    VALUES (3, 'assigned');
    INSERT INTO case_statuses (id, name)
    VALUES (4, 'accepted');
    INSERT INTO case_statuses (id, name)
    VALUES (5, 'in_progress');
    INSERT INTO case_statuses (id, name)
    VALUES (6, 'on_hold');
    INSERT INTO case_statuses (id, name)
    VALUES (7, 'completed');
    INSERT INTO case_statuses (id, name)
    VALUES (8, 'closed');
    INSERT INTO case_statuses (id, name)
    VALUES (9, 'reopened');
    INSERT INTO case_statuses (id, name)
    VALUES (10, 'rejected');
    INSERT INTO case_statuses (id, name)
    VALUES (11, 'cancelled');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    INSERT INTO roles (id, name)
    VALUES (1, 'customer');
    INSERT INTO roles (id, name)
    VALUES (2, 'staff');
    INSERT INTO roles (id, name)
    VALUES (3, 'technician');
    INSERT INTO roles (id, name)
    VALUES (4, 'manager');
    INSERT INTO roles (id, name)
    VALUES (5, 'admin');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_accounts_email ON accounts (email);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_accounts_role_id ON accounts (role_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_accounts_username ON accounts (username);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_asset_categories_code ON asset_categories (code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_asset_types_category_id ON asset_types (category_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_asset_types_code ON asset_types (code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_assets_manufacturer_id ON assets (manufacturer_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_assets_room_id_name ON assets (room_id, name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_assets_type_id ON assets (type_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_buildings_name ON buildings (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_case_categories_default_priority_id ON case_categories (default_priority_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_case_categories_group_name_name ON case_categories (group_name, name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_case_images_case_id ON case_images (case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_case_status_history_case_id ON case_status_history (case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_case_status_history_changed_by_id ON case_status_history (changed_by_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_case_status_history_new_status_id ON case_status_history (new_status_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_case_statuses_name ON case_statuses (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_cases_asset_id ON cases (asset_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_cases_assigned_technician_id ON cases (assigned_technician_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_cases_category_id ON cases (category_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_cases_priority_level_id ON cases (priority_level_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_cases_requesting_customer_id ON cases (requesting_customer_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_cases_room_id ON cases (room_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_cases_staff_id ON cases (staff_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_cases_status_id ON cases (status_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_cases_submitted_at ON cases (submitted_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_customers_room_id ON customers (room_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_floors_building_id_floor_number ON floors (building_id, floor_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_manager_building_assignments_building_id ON manager_building_assignments (building_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_manufacturers_name ON manufacturers (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_priority_levels_code ON priority_levels (code);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_roles_name ON roles (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_rooms_floor_id_room_number ON rooms (floor_id, room_number);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE UNIQUE INDEX ix_specialties_name ON specialties (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_staff_building_assignments_building_id ON staff_building_assignments (building_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_technician_rejections_technician_id ON technician_rejections (technician_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    CREATE INDEX ix_technician_specialties_specialty_id ON technician_specialties (specialty_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102030509_InitialSchemaErdV5') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261102030509_InitialSchemaErdV5', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE TABLE ai_conversations (
        id bigint GENERATED ALWAYS AS IDENTITY,
        context_type character varying(30) NOT NULL,
        context_id bigint,
        user_id bigint NOT NULL,
        CONSTRAINT pk_ai_conversations PRIMARY KEY (id),
        CONSTRAINT fk_ai_conversations_accounts_user_id FOREIGN KEY (user_id) REFERENCES accounts (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE TABLE audit_log_target_operations (
        id bigint NOT NULL,
        name character varying(50) NOT NULL,
        CONSTRAINT pk_audit_log_target_operations PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE TABLE audit_log_target_types (
        id bigint NOT NULL,
        name character varying(50) NOT NULL,
        CONSTRAINT pk_audit_log_target_types PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE TABLE notifications (
        id bigint GENERATED ALWAYS AS IDENTITY,
        user_id bigint NOT NULL,
        details character varying(500) NOT NULL,
        sent_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_notifications PRIMARY KEY (id),
        CONSTRAINT fk_notifications_accounts_user_id FOREIGN KEY (user_id) REFERENCES accounts (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE TABLE ai_messages (
        id bigint GENERATED ALWAYS AS IDENTITY,
        conversation_id bigint NOT NULL,
        message character varying(500) NOT NULL,
        reply text,
        sent_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_ai_messages PRIMARY KEY (id),
        CONSTRAINT fk_ai_messages_ai_conversations_conversation_id FOREIGN KEY (conversation_id) REFERENCES ai_conversations (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE TABLE audit_logs (
        id bigint GENERATED ALWAYS AS IDENTITY,
        admin_id bigint NOT NULL,
        target_type_id bigint NOT NULL,
        operation_id bigint NOT NULL,
        old_value text,
        new_value text,
        occurred_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_audit_logs PRIMARY KEY (id),
        CONSTRAINT fk_audit_logs_admins_admin_id FOREIGN KEY (admin_id) REFERENCES admins (id) ON DELETE RESTRICT,
        CONSTRAINT fk_audit_logs_audit_log_target_operations_operation_id FOREIGN KEY (operation_id) REFERENCES audit_log_target_operations (id) ON DELETE RESTRICT,
        CONSTRAINT fk_audit_logs_audit_log_target_types_target_type_id FOREIGN KEY (target_type_id) REFERENCES audit_log_target_types (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (1, 'sign_in');
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (2, 'create');
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (3, 'update');
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (4, 'change_role');
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (5, 'deactivate');
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (6, 'reactivate');
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (7, 'reset_password');
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (8, 'unlock');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    INSERT INTO audit_log_target_types (id, name)
    VALUES (1, 'account');
    INSERT INTO audit_log_target_types (id, name)
    VALUES (2, 'priority_level');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE UNIQUE INDEX ix_ai_conversations_user_id ON ai_conversations (user_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE UNIQUE INDEX ix_ai_messages_conversation_id ON ai_messages (conversation_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE UNIQUE INDEX ix_audit_log_target_operations_name ON audit_log_target_operations (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE UNIQUE INDEX ix_audit_log_target_types_name ON audit_log_target_types (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE INDEX ix_audit_logs_admin_id ON audit_logs (admin_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE INDEX ix_audit_logs_occurred_at ON audit_logs (occurred_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE INDEX ix_audit_logs_operation_id ON audit_logs (operation_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE INDEX ix_audit_logs_target_type_id ON audit_logs (target_type_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    CREATE INDEX ix_notifications_user_id_sent_at ON notifications (user_id, sent_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102033133_AddAuditNotificationsAi') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261102033133_AddAuditNotificationsAi', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102035151_AddAssetRetirementAndAuditTargets') THEN
    ALTER TABLE assets ADD retired_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102035151_AddAssetRetirementAndAuditTargets') THEN
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (9, 'delete');
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (10, 'retire');
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (11, 'import');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102035151_AddAssetRetirementAndAuditTargets') THEN
    INSERT INTO audit_log_target_types (id, name)
    VALUES (3, 'building');
    INSERT INTO audit_log_target_types (id, name)
    VALUES (4, 'floor');
    INSERT INTO audit_log_target_types (id, name)
    VALUES (5, 'room');
    INSERT INTO audit_log_target_types (id, name)
    VALUES (6, 'asset');
    INSERT INTO audit_log_target_types (id, name)
    VALUES (7, 'case_category');
    INSERT INTO audit_log_target_types (id, name)
    VALUES (8, 'asset_category');
    INSERT INTO audit_log_target_types (id, name)
    VALUES (9, 'asset_type');
    INSERT INTO audit_log_target_types (id, name)
    VALUES (10, 'manufacturer');
    INSERT INTO audit_log_target_types (id, name)
    VALUES (11, 'specialty');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102035151_AddAssetRetirementAndAuditTargets') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261102035151_AddAssetRetirementAndAuditTargets', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102041202_AddCostsNotFixedAndSlaReminders') THEN
    ALTER TABLE cases ADD not_fixed_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102041202_AddCostsNotFixedAndSlaReminders') THEN
    ALTER TABLE cases ADD not_fixed_reason character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102041202_AddCostsNotFixedAndSlaReminders') THEN
    ALTER TABLE cases ADD sla_overdue_notified_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102041202_AddCostsNotFixedAndSlaReminders') THEN
    ALTER TABLE cases ADD sla_warned_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102041202_AddCostsNotFixedAndSlaReminders') THEN
    CREATE TABLE costs (
        id bigint GENERATED ALWAYS AS IDENTITY,
        case_id bigint NOT NULL,
        name character varying(150) NOT NULL,
        description character varying(300),
        amount numeric(14,2) NOT NULL,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_costs PRIMARY KEY (id),
        CONSTRAINT ck_costs_amount CHECK (amount >= 0),
        CONSTRAINT fk_costs_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102041202_AddCostsNotFixedAndSlaReminders') THEN
    CREATE INDEX ix_costs_case_id ON costs (case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102041202_AddCostsNotFixedAndSlaReminders') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261102041202_AddCostsNotFixedAndSlaReminders', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    ALTER TABLE cases ADD trigger_work_order_id bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE TABLE case_checklists (
        id bigint GENERATED ALWAYS AS IDENTITY,
        name character varying(120) NOT NULL,
        description character varying(500),
        category_id bigint NOT NULL,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_case_checklists PRIMARY KEY (id),
        CONSTRAINT fk_case_checklists_case_categories_category_id FOREIGN KEY (category_id) REFERENCES case_categories (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE TABLE frequency_types (
        id bigint NOT NULL,
        name character varying(50) NOT NULL,
        CONSTRAINT pk_frequency_types PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE TABLE task_statuses (
        id bigint NOT NULL,
        name character varying(50) NOT NULL,
        CONSTRAINT pk_task_statuses PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE TABLE trigger_statuses (
        id bigint NOT NULL,
        name character varying(50) NOT NULL,
        CONSTRAINT pk_trigger_statuses PRIMARY KEY (id)
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE TABLE checklist_tasks (
        id bigint GENERATED ALWAYS AS IDENTITY,
        checklist_id bigint NOT NULL,
        name character varying(200) NOT NULL,
        description character varying(500),
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_checklist_tasks PRIMARY KEY (id),
        CONSTRAINT fk_checklist_tasks_case_checklists_checklist_id FOREIGN KEY (checklist_id) REFERENCES case_checklists (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE TABLE case_tasks (
        id bigint GENERATED ALWAYS AS IDENTITY,
        case_id bigint NOT NULL,
        name character varying(200) NOT NULL,
        description character varying(500),
        status_id bigint NOT NULL,
        repair_case_id bigint,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_case_tasks PRIMARY KEY (id),
        CONSTRAINT fk_case_tasks_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE,
        CONSTRAINT fk_case_tasks_cases_repair_case_id FOREIGN KEY (repair_case_id) REFERENCES cases (id) ON DELETE SET NULL,
        CONSTRAINT fk_case_tasks_task_statuses_status_id FOREIGN KEY (status_id) REFERENCES task_statuses (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE TABLE maintenance_triggers (
        id bigint GENERATED ALWAYS AS IDENTITY,
        frequency integer NOT NULL,
        frequency_type_id bigint NOT NULL,
        staff_id bigint NOT NULL,
        approving_manager_id bigint,
        status_id bigint NOT NULL,
        last_paused timestamp with time zone,
        last_triggered timestamp with time zone,
        lead_days integer NOT NULL,
        reject_reason character varying(500),
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_maintenance_triggers PRIMARY KEY (id),
        CONSTRAINT ck_maintenance_triggers_frequency CHECK (frequency > 0),
        CONSTRAINT ck_maintenance_triggers_lead_days CHECK (lead_days >= 0),
        CONSTRAINT fk_maintenance_triggers_frequency_types_frequency_type_id FOREIGN KEY (frequency_type_id) REFERENCES frequency_types (id) ON DELETE RESTRICT,
        CONSTRAINT fk_maintenance_triggers_managers_approving_manager_id FOREIGN KEY (approving_manager_id) REFERENCES managers (id) ON DELETE RESTRICT,
        CONSTRAINT fk_maintenance_triggers_staff_staff_id FOREIGN KEY (staff_id) REFERENCES staff (id) ON DELETE RESTRICT,
        CONSTRAINT fk_maintenance_triggers_trigger_statuses_status_id FOREIGN KEY (status_id) REFERENCES trigger_statuses (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE TABLE task_images (
        id bigint GENERATED ALWAYS AS IDENTITY,
        task_id bigint NOT NULL,
        image character varying(300) NOT NULL,
        notes character varying(500),
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_task_images PRIMARY KEY (id),
        CONSTRAINT fk_task_images_case_tasks_task_id FOREIGN KEY (task_id) REFERENCES case_tasks (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE TABLE task_notes (
        id bigint GENERATED ALWAYS AS IDENTITY,
        task_id bigint NOT NULL,
        note character varying(1000) NOT NULL,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_task_notes PRIMARY KEY (id),
        CONSTRAINT fk_task_notes_case_tasks_task_id FOREIGN KEY (task_id) REFERENCES case_tasks (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE TABLE maintenance_work_order_details (
        id bigint GENERATED ALWAYS AS IDENTITY,
        trigger_id bigint NOT NULL,
        checklist_id bigint NOT NULL,
        estimated_hours numeric(6,2),
        priority_level_id bigint NOT NULL,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_maintenance_work_order_details PRIMARY KEY (id),
        CONSTRAINT ck_maintenance_work_order_details_estimated_hours CHECK (estimated_hours IS NULL OR estimated_hours > 0),
        CONSTRAINT fk_maintenance_work_order_details_case_checklists_checklist_id FOREIGN KEY (checklist_id) REFERENCES case_checklists (id) ON DELETE RESTRICT,
        CONSTRAINT fk_maintenance_work_order_details_maintenance_triggers_trigger FOREIGN KEY (trigger_id) REFERENCES maintenance_triggers (id) ON DELETE CASCADE,
        CONSTRAINT fk_maintenance_work_order_details_priority_levels_priority_lev FOREIGN KEY (priority_level_id) REFERENCES priority_levels (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE TABLE maintenance_work_order_assets (
        work_order_detail_id bigint NOT NULL,
        asset_id bigint NOT NULL,
        technician_id bigint,
        start_time date NOT NULL,
        end_time date,
        last_due_date date,
        CONSTRAINT pk_maintenance_work_order_assets PRIMARY KEY (work_order_detail_id, asset_id),
        CONSTRAINT fk_maintenance_work_order_assets_assets_asset_id FOREIGN KEY (asset_id) REFERENCES assets (id) ON DELETE RESTRICT,
        CONSTRAINT fk_maintenance_work_order_assets_maintenance_work_order_detail FOREIGN KEY (work_order_detail_id) REFERENCES maintenance_work_order_details (id) ON DELETE CASCADE,
        CONSTRAINT fk_maintenance_work_order_assets_technicians_technician_id FOREIGN KEY (technician_id) REFERENCES technicians (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    INSERT INTO frequency_types (id, name)
    VALUES (1, 'day');
    INSERT INTO frequency_types (id, name)
    VALUES (2, 'week');
    INSERT INTO frequency_types (id, name)
    VALUES (3, 'month');
    INSERT INTO frequency_types (id, name)
    VALUES (4, 'year');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    INSERT INTO task_statuses (id, name)
    VALUES (1, 'pending');
    INSERT INTO task_statuses (id, name)
    VALUES (2, 'pass');
    INSERT INTO task_statuses (id, name)
    VALUES (3, 'fail');
    INSERT INTO task_statuses (id, name)
    VALUES (4, 'not_applicable');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    INSERT INTO trigger_statuses (id, name)
    VALUES (1, 'pending_approval');
    INSERT INTO trigger_statuses (id, name)
    VALUES (2, 'active');
    INSERT INTO trigger_statuses (id, name)
    VALUES (3, 'rejected');
    INSERT INTO trigger_statuses (id, name)
    VALUES (4, 'paused');
    INSERT INTO trigger_statuses (id, name)
    VALUES (5, 'ended');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_cases_trigger_work_order_id ON cases (trigger_work_order_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_case_checklists_category_id ON case_checklists (category_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE UNIQUE INDEX ix_case_checklists_name ON case_checklists (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_case_tasks_case_id ON case_tasks (case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_case_tasks_repair_case_id ON case_tasks (repair_case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_case_tasks_status_id ON case_tasks (status_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_checklist_tasks_checklist_id ON checklist_tasks (checklist_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE UNIQUE INDEX ix_frequency_types_name ON frequency_types (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_maintenance_triggers_approving_manager_id ON maintenance_triggers (approving_manager_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_maintenance_triggers_frequency_type_id ON maintenance_triggers (frequency_type_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_maintenance_triggers_staff_id ON maintenance_triggers (staff_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_maintenance_triggers_status_id ON maintenance_triggers (status_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_maintenance_work_order_assets_asset_id ON maintenance_work_order_assets (asset_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_maintenance_work_order_assets_technician_id ON maintenance_work_order_assets (technician_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_maintenance_work_order_details_checklist_id ON maintenance_work_order_details (checklist_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_maintenance_work_order_details_priority_level_id ON maintenance_work_order_details (priority_level_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_maintenance_work_order_details_trigger_id ON maintenance_work_order_details (trigger_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_task_images_task_id ON task_images (task_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE INDEX ix_task_notes_task_id ON task_notes (task_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE UNIQUE INDEX ix_task_statuses_name ON task_statuses (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    CREATE UNIQUE INDEX ix_trigger_statuses_name ON trigger_statuses (name);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    ALTER TABLE cases ADD CONSTRAINT fk_cases_maintenance_work_order_details_trigger_work_order_id FOREIGN KEY (trigger_work_order_id) REFERENCES maintenance_work_order_details (id) ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102074916_AddPreventiveMaintenance') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261102074916_AddPreventiveMaintenance', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD accept_reminded_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD acknowledged_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD backup_alerted_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD emergency_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD incident_damage character varying(1000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD incident_follow_up character varying(32);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD incident_lessons character varying(1000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD incident_reported_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD made_safe_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD manager_alerted_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD merged_into_case_id bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    CREATE INDEX ix_cases_merged_into_case_id ON cases (merged_into_case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD CONSTRAINT ck_cases_incident_follow_up CHECK (incident_follow_up IN ('none', 'preventive_plan', 'replacement_review'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    ALTER TABLE cases ADD CONSTRAINT fk_cases_cases_merged_into_case_id FOREIGN KEY (merged_into_case_id) REFERENCES cases (id) ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    UPDATE cases SET emergency_at = submitted_at, acknowledged_at = submitted_at
    WHERE emergency_at IS NULL
      AND priority_level_id = (SELECT id FROM priority_levels WHERE code = 'emergency')
      AND status_id <> (SELECT id FROM case_statuses WHERE name = 'pending');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102083411_AddEmergencyFlow') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261102083411_AddEmergencyFlow', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE case_images DROP CONSTRAINT ck_case_images_kind;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE cases ADD assessed_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE cases ADD assessment_cause character varying(1000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE cases ADD assessment_condition character varying(1000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE cases ADD assessment_recommendation character varying(32);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE cases ADD is_survey boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE cases ADD replacement_model character varying(150);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE cases ADD replacement_serial character varying(100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE assets ADD replaces_asset_id bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE asset_types ADD expected_life_years integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    CREATE TABLE asset_replacement_requests (
        id bigint GENERATED ALWAYS AS IDENTITY,
        case_id bigint NOT NULL,
        old_asset_id bigint NOT NULL,
        new_model character varying(150) NOT NULL,
        new_serial character varying(100),
        requested_by_id bigint NOT NULL,
        status character varying(32) NOT NULL,
        new_asset_id bigint,
        finished_at timestamp with time zone,
        dismiss_reason character varying(500),
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_asset_replacement_requests PRIMARY KEY (id),
        CONSTRAINT ck_asset_replacement_requests_status CHECK (status IN ('open', 'done', 'dismissed')),
        CONSTRAINT fk_asset_replacement_requests_assets_new_asset_id FOREIGN KEY (new_asset_id) REFERENCES assets (id) ON DELETE RESTRICT,
        CONSTRAINT fk_asset_replacement_requests_assets_old_asset_id FOREIGN KEY (old_asset_id) REFERENCES assets (id) ON DELETE RESTRICT,
        CONSTRAINT fk_asset_replacement_requests_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE RESTRICT,
        CONSTRAINT fk_asset_replacement_requests_staff_requested_by_id FOREIGN KEY (requested_by_id) REFERENCES staff (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    CREATE TABLE case_third_parties (
        id bigint GENERATED ALWAYS AS IDENTITY,
        case_id bigint NOT NULL,
        kind character varying(32) NOT NULL,
        job character varying(32) NOT NULL,
        status character varying(32) NOT NULL,
        company_name character varying(150) NOT NULL,
        contact character varying(150) NOT NULL,
        appointment_at timestamp with time zone,
        note character varying(500),
        redo_count integer NOT NULL,
        quote_bearer character varying(32),
        quote_sent_to character varying(150),
        quote_sent_at timestamp with time zone,
        quote_reminded_at timestamp with time zone,
        decision_go boolean,
        decided_by character varying(150),
        decided_at timestamp with time zone,
        evidence_image character varying(300),
        finished_at timestamp with time zone,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_case_third_parties PRIMARY KEY (id),
        CONSTRAINT ck_case_third_parties_job CHECK (job IN ('repair', 'replace')),
        CONSTRAINT ck_case_third_parties_kind CHECK (kind IN ('warranty', 'contract', 'quote')),
        CONSTRAINT ck_case_third_parties_quote_bearer CHECK (quote_bearer IN ('building', 'customer')),
        CONSTRAINT ck_case_third_parties_redo_count CHECK (redo_count >= 0),
        CONSTRAINT ck_case_third_parties_status CHECK (status IN ('quoting', 'awaiting_decision', 'working', 'failed_check', 'declined', 'done', 'cancelled')),
        CONSTRAINT fk_case_third_parties_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE cases ADD CONSTRAINT ck_cases_assessment_recommendation CHECK (assessment_recommendation IN ('repairable', 'replace', 'specialist'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE case_images ADD CONSTRAINT ck_case_images_kind CHECK (kind IN ('report', 'before', 'after', 'assessment'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    CREATE INDEX ix_assets_replaces_asset_id ON assets (replaces_asset_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE asset_types ADD CONSTRAINT ck_asset_types_expected_life_years CHECK (expected_life_years IS NULL OR expected_life_years BETWEEN 1 AND 100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    CREATE UNIQUE INDEX ix_asset_replacement_requests_case_id ON asset_replacement_requests (case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    CREATE INDEX ix_asset_replacement_requests_new_asset_id ON asset_replacement_requests (new_asset_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    CREATE INDEX ix_asset_replacement_requests_old_asset_id ON asset_replacement_requests (old_asset_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    CREATE INDEX ix_asset_replacement_requests_requested_by_id ON asset_replacement_requests (requested_by_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    CREATE INDEX ix_case_third_parties_case_id ON case_third_parties (case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    ALTER TABLE assets ADD CONSTRAINT fk_assets_assets_replaces_asset_id FOREIGN KEY (replaces_asset_id) REFERENCES assets (id) ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261102142403_AddRepairOrReplace') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261102142403_AddRepairOrReplace', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    ALTER TABLE cases DROP CONSTRAINT ck_cases_cost_bearer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    ALTER TABLE case_categories DROP CONSTRAINT ck_case_categories_default_cost_bearer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    UPDATE cases SET status_id = 2 WHERE status_id = 3;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    UPDATE case_status_history SET new_status_id = 2 WHERE new_status_id = 3;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    DELETE FROM case_statuses
    WHERE id = 3;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    ALTER TABLE cases DROP COLUMN cost_bearer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    ALTER TABLE case_categories DROP COLUMN default_cost_bearer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    ALTER TABLE cases ADD planned_end_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    ALTER TABLE cases ADD planned_start_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    ALTER TABLE cases ADD previous_case_id bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    ALTER TABLE case_tasks ADD done_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    ALTER TABLE case_tasks ADD done_by character varying(32);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    CREATE TABLE case_followers (
        case_id bigint NOT NULL,
        customer_id bigint NOT NULL,
        added_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_case_followers PRIMARY KEY (case_id, customer_id),
        CONSTRAINT fk_case_followers_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE,
        CONSTRAINT fk_case_followers_customers_customer_id FOREIGN KEY (customer_id) REFERENCES customers (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    CREATE INDEX ix_cases_previous_case_id ON cases (previous_case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    ALTER TABLE cases ADD CONSTRAINT ck_cases_planned_window CHECK (planned_start_at IS NULL OR planned_end_at IS NULL OR planned_end_at > planned_start_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    ALTER TABLE case_tasks ADD CONSTRAINT ck_case_tasks_done_by CHECK (done_by IN ('technician', 'third_party'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    CREATE INDEX ix_case_followers_customer_id ON case_followers (customer_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    ALTER TABLE cases ADD CONSTRAINT fk_cases_cases_previous_case_id FOREIGN KEY (previous_case_id) REFERENCES cases (id) ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    INSERT INTO case_tasks (case_id, name, status_id, done_by, done_at)
    SELECT c.id, left(c.title, 200),
           CASE WHEN c.status_id IN (7, 8) THEN 2 ELSE 1 END,
           CASE WHEN c.status_id IN (7, 8) AND c.assigned_technician_id IS NOT NULL THEN 'technician' END,
           CASE WHEN c.status_id IN (7, 8) THEN c.completed_at END
    FROM cases c
    WHERE c.status_id NOT IN (1, 10, 11)
      AND NOT EXISTS (SELECT 1 FROM case_tasks t WHERE t.case_id = c.id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109011657_StaffWorkOrderMeeting0711') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261109011657_StaffWorkOrderMeeting0711', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109080818_TechnicianWorkClockAndReceipts') THEN
    ALTER TABLE costs ADD receipt_code character varying(100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109080818_TechnicianWorkClockAndReceipts') THEN
    ALTER TABLE costs ADD receipt_image character varying(300);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109080818_TechnicianWorkClockAndReceipts') THEN
    ALTER TABLE cases ADD clock_started_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261109080818_TechnicianWorkClockAndReceipts') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261109080818_TechnicianWorkClockAndReceipts', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261116151052_AiConversationsOneToMany') THEN
    DROP INDEX ix_ai_messages_conversation_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261116151052_AiConversationsOneToMany') THEN
    DROP INDEX ix_ai_conversations_user_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261116151052_AiConversationsOneToMany') THEN
    ALTER TABLE ai_messages ALTER COLUMN message TYPE character varying(2000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261116151052_AiConversationsOneToMany') THEN
    CREATE INDEX ix_ai_messages_conversation_id ON ai_messages (conversation_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261116151052_AiConversationsOneToMany') THEN
    CREATE INDEX ix_ai_conversations_user_id ON ai_conversations (user_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261116151052_AiConversationsOneToMany') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261116151052_AiConversationsOneToMany', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261116163243_EnableRowLevelSecurity') THEN
    DO $$
    DECLARE t record;
    BEGIN
        FOR t IN SELECT tablename FROM pg_tables WHERE schemaname = current_schema() LOOP
            EXECUTE format('ALTER TABLE %I ENABLE ROW LEVEL SECURITY', t.tablename);
        END LOOP;
    END $$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261116163243_EnableRowLevelSecurity') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261116163243_EnableRowLevelSecurity', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118132008_IntakeRulesMeeting1811') THEN
    ALTER TABLE specialties ADD archived_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118132008_IntakeRulesMeeting1811') THEN
    ALTER TABLE customers ALTER COLUMN room_id DROP NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118132008_IntakeRulesMeeting1811') THEN
    ALTER TABLE case_categories ADD archived_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118132008_IntakeRulesMeeting1811') THEN
    ALTER TABLE case_categories ADD asset_type_id bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118132008_IntakeRulesMeeting1811') THEN
    CREATE INDEX ix_case_categories_asset_type_id ON case_categories (asset_type_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118132008_IntakeRulesMeeting1811') THEN
    ALTER TABLE case_categories ADD CONSTRAINT fk_case_categories_asset_types_asset_type_id FOREIGN KEY (asset_type_id) REFERENCES asset_types (id) ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118132008_IntakeRulesMeeting1811') THEN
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
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118132008_IntakeRulesMeeting1811') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261118132008_IntakeRulesMeeting1811', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118135144_CaseScreensMeeting1811') THEN
    ALTER TABLE costs ADD added_by_id bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118135144_CaseScreensMeeting1811') THEN
    CREATE INDEX ix_costs_added_by_id ON costs (added_by_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118135144_CaseScreensMeeting1811') THEN
    ALTER TABLE costs ADD CONSTRAINT fk_costs_accounts_added_by_id FOREIGN KEY (added_by_id) REFERENCES accounts (id) ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118135144_CaseScreensMeeting1811') THEN
    UPDATE cases AS c
    SET merged_into_case_id = target.id
    FROM case_status_history AS h
    JOIN cases AS target ON target.id = substring(h.reason from '\(see CS-0*([0-9]+)\)$')::bigint
    WHERE h.case_id = c.id
      AND c.status_id = 10
      AND c.merged_into_case_id IS NULL
      AND h.reason LIKE 'A case for this problem already exists:%';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261118135144_CaseScreensMeeting1811') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261118135144_CaseScreensMeeting1811', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    ALTER TABLE maintenance_work_order_details ADD end_date date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    ALTER TABLE maintenance_work_order_details ADD frequency integer NOT NULL DEFAULT 1;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    ALTER TABLE maintenance_work_order_details ADD frequency_type_id bigint NOT NULL DEFAULT 3;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    ALTER TABLE maintenance_work_order_details ADD lead_days integer NOT NULL DEFAULT 3;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    ALTER TABLE maintenance_work_order_details ADD start_date date NOT NULL DEFAULT (CURRENT_DATE);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    ALTER TABLE maintenance_triggers ADD archived_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    ALTER TABLE maintenance_triggers ADD description character varying(500);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    ALTER TABLE maintenance_triggers ADD name character varying(120);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    -- Each old plan had one trigger: it takes the plan's schedule and its assets' first and last days.
    UPDATE maintenance_work_order_details AS d
    SET frequency = t.frequency,
        frequency_type_id = t.frequency_type_id,
        lead_days = t.lead_days,
        start_date = COALESCE((SELECT min(a.start_time) FROM maintenance_work_order_assets AS a
                               WHERE a.work_order_detail_id = d.id), CURRENT_DATE),
        end_date = (SELECT CASE WHEN count(*) = 0 OR bool_or(a.end_time IS NULL) THEN NULL ELSE max(a.end_time) END
                    FROM maintenance_work_order_assets AS a WHERE a.work_order_detail_id = d.id)
    FROM maintenance_triggers AS t
    WHERE t.id = d.trigger_id;

    -- Old plans were named "checklist · building" on screen: keep that as their name.
    UPDATE maintenance_triggers AS t
    SET name = left(x.checklist || ' · ' || x.building, 120)
    FROM (SELECT DISTINCT ON (d.trigger_id) d.trigger_id, c.name AS checklist, b.name AS building
          FROM maintenance_work_order_details AS d
          JOIN case_checklists AS c ON c.id = d.checklist_id
          JOIN maintenance_work_order_assets AS a ON a.work_order_detail_id = d.id
          JOIN assets AS s ON s.id = a.asset_id
          JOIN rooms AS r ON r.id = s.room_id
          JOIN floors AS f ON f.id = r.floor_id
          JOIN buildings AS b ON b.id = f.building_id
          ORDER BY d.trigger_id, d.id) AS x
    WHERE x.trigger_id = t.id AND t.name IS NULL;

    -- "Ended" plans are the archived ones now.
    UPDATE maintenance_triggers SET archived_at = updated_at WHERE status_id = 5 AND archived_at IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    UPDATE trigger_statuses SET name = 'archived'
    WHERE id = 5;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    CREATE INDEX ix_maintenance_work_order_details_frequency_type_id ON maintenance_work_order_details (frequency_type_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    ALTER TABLE maintenance_work_order_details ADD CONSTRAINT ck_maintenance_work_order_details_end_date CHECK (end_date IS NULL OR end_date >= start_date);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    ALTER TABLE maintenance_work_order_details ADD CONSTRAINT ck_maintenance_work_order_details_frequency CHECK (frequency > 0);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    ALTER TABLE maintenance_work_order_details ADD CONSTRAINT ck_maintenance_work_order_details_lead_days CHECK (lead_days >= 0);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    ALTER TABLE maintenance_work_order_details ADD CONSTRAINT fk_maintenance_work_order_details_frequency_types_frequency_ty FOREIGN KEY (frequency_type_id) REFERENCES frequency_types (id) ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119084847_MaintenanceTriggersMeeting1811') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261119084847_MaintenanceTriggersMeeting1811', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119095602_AssetChangeListsMeeting1811') THEN
    CREATE TABLE asset_change_lists (
        id bigint GENERATED ALWAYS AS IDENTITY,
        building_id bigint NOT NULL,
        title character varying(120) NOT NULL,
        note character varying(500),
        status character varying(32) NOT NULL,
        staff_id bigint NOT NULL,
        reviewer_id bigint,
        submitted_at timestamp with time zone,
        reviewed_at timestamp with time zone,
        reject_reason character varying(500),
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_asset_change_lists PRIMARY KEY (id),
        CONSTRAINT ck_asset_change_lists_status CHECK (status IN ('draft', 'pending', 'approved', 'rejected')),
        CONSTRAINT fk_asset_change_lists_buildings_building_id FOREIGN KEY (building_id) REFERENCES buildings (id) ON DELETE RESTRICT,
        CONSTRAINT fk_asset_change_lists_managers_reviewer_id FOREIGN KEY (reviewer_id) REFERENCES managers (id) ON DELETE RESTRICT,
        CONSTRAINT fk_asset_change_lists_staff_staff_id FOREIGN KEY (staff_id) REFERENCES staff (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119095602_AssetChangeListsMeeting1811') THEN
    CREATE TABLE asset_change_items (
        id bigint GENERATED ALWAYS AS IDENTITY,
        list_id bigint NOT NULL,
        position integer NOT NULL,
        kind character varying(32) NOT NULL,
        key character varying(20) NOT NULL,
        parent_key character varying(20),
        floor_id bigint,
        room_id bigint,
        asset_id bigint,
        name character varying(150),
        type_id bigint,
        manufacturer_id bigint,
        has_copyright boolean,
        warranty_end_date date,
        target_label character varying(300),
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_asset_change_items PRIMARY KEY (id),
        CONSTRAINT ck_asset_change_items_kind CHECK (kind IN ('add_floor', 'rename_floor', 'delete_floor', 'add_room', 'rename_room', 'delete_room', 'add_asset', 'edit_asset', 'retire_asset', 'delete_asset')),
        CONSTRAINT fk_asset_change_items_asset_change_lists_list_id FOREIGN KEY (list_id) REFERENCES asset_change_lists (id) ON DELETE CASCADE,
        CONSTRAINT fk_asset_change_items_asset_types_type_id FOREIGN KEY (type_id) REFERENCES asset_types (id) ON DELETE RESTRICT,
        CONSTRAINT fk_asset_change_items_assets_asset_id FOREIGN KEY (asset_id) REFERENCES assets (id) ON DELETE SET NULL,
        CONSTRAINT fk_asset_change_items_floors_floor_id FOREIGN KEY (floor_id) REFERENCES floors (id) ON DELETE SET NULL,
        CONSTRAINT fk_asset_change_items_manufacturers_manufacturer_id FOREIGN KEY (manufacturer_id) REFERENCES manufacturers (id) ON DELETE RESTRICT,
        CONSTRAINT fk_asset_change_items_rooms_room_id FOREIGN KEY (room_id) REFERENCES rooms (id) ON DELETE SET NULL
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119095602_AssetChangeListsMeeting1811') THEN
    CREATE INDEX ix_asset_change_items_asset_id ON asset_change_items (asset_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119095602_AssetChangeListsMeeting1811') THEN
    CREATE INDEX ix_asset_change_items_floor_id ON asset_change_items (floor_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119095602_AssetChangeListsMeeting1811') THEN
    CREATE UNIQUE INDEX ix_asset_change_items_list_id_key ON asset_change_items (list_id, key);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119095602_AssetChangeListsMeeting1811') THEN
    CREATE INDEX ix_asset_change_items_manufacturer_id ON asset_change_items (manufacturer_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119095602_AssetChangeListsMeeting1811') THEN
    CREATE INDEX ix_asset_change_items_room_id ON asset_change_items (room_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119095602_AssetChangeListsMeeting1811') THEN
    CREATE INDEX ix_asset_change_items_type_id ON asset_change_items (type_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119095602_AssetChangeListsMeeting1811') THEN
    CREATE INDEX ix_asset_change_lists_building_id_status ON asset_change_lists (building_id, status);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119095602_AssetChangeListsMeeting1811') THEN
    CREATE INDEX ix_asset_change_lists_reviewer_id ON asset_change_lists (reviewer_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119095602_AssetChangeListsMeeting1811') THEN
    CREATE INDEX ix_asset_change_lists_staff_id ON asset_change_lists (staff_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261119095602_AssetChangeListsMeeting1811') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261119095602_AssetChangeListsMeeting1811', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124092142_AssetTreeChangesMeeting1811') THEN
    ALTER TABLE asset_change_items DROP CONSTRAINT ck_asset_change_items_kind;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124092142_AssetTreeChangesMeeting1811') THEN
    ALTER TABLE rooms ADD deleted_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124092142_AssetTreeChangesMeeting1811') THEN
    ALTER TABLE floors ADD deleted_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124092142_AssetTreeChangesMeeting1811') THEN
    ALTER TABLE buildings ADD deleted_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124092142_AssetTreeChangesMeeting1811') THEN
    ALTER TABLE asset_change_lists ALTER COLUMN building_id DROP NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124092142_AssetTreeChangesMeeting1811') THEN
    ALTER TABLE asset_change_items ADD address character varying(200);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124092142_AssetTreeChangesMeeting1811') THEN
    ALTER TABLE asset_change_items ADD building_id bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124092142_AssetTreeChangesMeeting1811') THEN
    CREATE INDEX ix_asset_change_items_building_id ON asset_change_items (building_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124092142_AssetTreeChangesMeeting1811') THEN
    ALTER TABLE asset_change_items ADD CONSTRAINT ck_asset_change_items_kind CHECK (kind IN ('add_building', 'edit_building', 'delete_building', 'add_floor', 'rename_floor', 'delete_floor', 'add_room', 'rename_room', 'delete_room', 'add_asset', 'edit_asset', 'retire_asset', 'delete_asset'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124092142_AssetTreeChangesMeeting1811') THEN
    ALTER TABLE asset_change_items ADD CONSTRAINT fk_asset_change_items_buildings_building_id FOREIGN KEY (building_id) REFERENCES buildings (id) ON DELETE SET NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124092142_AssetTreeChangesMeeting1811') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261124092142_AssetTreeChangesMeeting1811', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124094927_CaseReassignClosureMeeting1811') THEN
    ALTER TABLE cases ADD reassigned_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124094927_CaseReassignClosureMeeting1811') THEN
    UPDATE cases AS c
    SET reassigned_at = c.closed_at
    FROM cases AS n
    WHERE n.previous_case_id = c.id AND c.status_id = 8 AND c.reassigned_at IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124094927_CaseReassignClosureMeeting1811') THEN
    INSERT INTO task_statuses (id, name)
    VALUES (5, 'moved');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261124094927_CaseReassignClosureMeeting1811') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261124094927_CaseReassignClosureMeeting1811', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261125145906_EnableRlsOnAssetChangeLists') THEN
    ALTER TABLE asset_change_lists ENABLE ROW LEVEL SECURITY;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261125145906_EnableRlsOnAssetChangeLists') THEN
    ALTER TABLE asset_change_items ENABLE ROW LEVEL SECURITY;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261125145906_EnableRlsOnAssetChangeLists') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261125145906_EnableRlsOnAssetChangeLists', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201031916_AuditEveryRole') THEN
    ALTER TABLE audit_logs ALTER COLUMN admin_id DROP NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201031916_AuditEveryRole') THEN
    ALTER TABLE audit_logs ADD account_id bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201031916_AuditEveryRole') THEN
    UPDATE audit_logs SET account_id = admin_id WHERE account_id IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201031916_AuditEveryRole') THEN
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (12, 'action');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201031916_AuditEveryRole') THEN
    INSERT INTO audit_log_target_types (id, name)
    VALUES (12, 'case');
    INSERT INTO audit_log_target_types (id, name)
    VALUES (13, 'maintenance_plan');
    INSERT INTO audit_log_target_types (id, name)
    VALUES (14, 'asset_change_list');
    INSERT INTO audit_log_target_types (id, name)
    VALUES (15, 'checklist');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201031916_AuditEveryRole') THEN
    CREATE INDEX ix_audit_logs_account_id ON audit_logs (account_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201031916_AuditEveryRole') THEN
    ALTER TABLE audit_logs ADD CONSTRAINT fk_audit_logs_accounts_account_id FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201031916_AuditEveryRole') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261201031916_AuditEveryRole', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201032522_PlanDatesTriggerTemplates') THEN
    ALTER TABLE maintenance_triggers ADD end_date date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201032522_PlanDatesTriggerTemplates') THEN
    ALTER TABLE maintenance_triggers ADD start_date date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201032522_PlanDatesTriggerTemplates') THEN
    UPDATE maintenance_triggers AS p
    SET start_date = d.first_due,
        end_date = CASE WHEN d.open_ended THEN NULL ELSE d.last_end END
    FROM (
        SELECT trigger_id,
               MIN(start_date) AS first_due,
               MAX(end_date) AS last_end,
               BOOL_OR(end_date IS NULL) AS open_ended
        FROM maintenance_work_order_details
        GROUP BY trigger_id
    ) AS d
    WHERE d.trigger_id = p.id AND p.start_date IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201032522_PlanDatesTriggerTemplates') THEN
    ALTER TABLE maintenance_triggers ADD CONSTRAINT ck_maintenance_triggers_dates CHECK (end_date IS NULL OR start_date IS NULL OR end_date >= start_date);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261201032522_PlanDatesTriggerTemplates') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261201032522_PlanDatesTriggerTemplates', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161147_RelaxLeftoverColumns') THEN
    ALTER TABLE rooms ALTER COLUMN is_common_area SET DEFAULT false;
    ALTER TABLE case_categories
        ALTER COLUMN is_emergency SET DEFAULT false,
        ALTER COLUMN photo_required SET DEFAULT false;
    ALTER TABLE maintenance_triggers
        ALTER COLUMN frequency SET DEFAULT 1,
        ALTER COLUMN frequency_type_id SET DEFAULT 3,
        ALTER COLUMN lead_days SET DEFAULT 3;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161147_RelaxLeftoverColumns') THEN
    DO $relax$
    DECLARE
        normal_id   bigint := (SELECT id FROM priority_levels WHERE code = 'normal');
        category_id bigint;
    BEGIN
        IF normal_id IS NULL THEN
            RETURN;
        END IF;

        EXECUTE format('ALTER TABLE case_categories ALTER COLUMN default_priority_id SET DEFAULT %s', normal_id);

        INSERT INTO case_categories (group_name, name, default_priority_id, archived_at)
        VALUES ('General', 'Preventive maintenance', normal_id, now())
        ON CONFLICT (group_name, name) DO NOTHING;
        SELECT c.id INTO category_id FROM case_categories c
        WHERE c.group_name = 'General' AND c.name = 'Preventive maintenance';
        EXECUTE format('ALTER TABLE case_checklists ALTER COLUMN category_id SET DEFAULT %s', category_id);
    END
    $relax$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161147_RelaxLeftoverColumns') THEN
    -- the actor of an audit row
    UPDATE audit_logs SET account_id = admin_id WHERE account_id IS NULL AND admin_id IS NOT NULL;

    -- an asset row without its own last day followed its trigger's
    UPDATE maintenance_work_order_assets AS a
    SET end_time = d.end_date
    FROM maintenance_work_order_details AS d
    WHERE d.id = a.work_order_detail_id AND a.end_time IS NULL AND d.end_date IS NOT NULL;

    -- photo kinds and hold reasons nothing writes any more
    UPDATE case_images SET kind = 'report' WHERE kind IN ('before', 'after');
    UPDATE cases SET hold_reason = NULL WHERE hold_reason IN ('waiting_parts', 'waiting_customer');

    -- a case is continued by one case at most (unique in DropLeftovers). The app cannot make two; if a race ever
    -- did, the first one keeps the link
    UPDATE cases AS c
    SET previous_case_id = NULL
    WHERE EXISTS (SELECT 1 FROM cases x WHERE x.previous_case_id = c.previous_case_id AND x.id < c.id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161147_RelaxLeftoverColumns') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261202161147_RelaxLeftoverColumns', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    -- the actor of an audit row
    UPDATE audit_logs SET account_id = admin_id WHERE account_id IS NULL AND admin_id IS NOT NULL;

    -- an asset row without its own last day followed its trigger's
    UPDATE maintenance_work_order_assets AS a
    SET end_time = d.end_date
    FROM maintenance_work_order_details AS d
    WHERE d.id = a.work_order_detail_id AND a.end_time IS NULL AND d.end_date IS NOT NULL;

    -- photo kinds and hold reasons nothing writes any more
    UPDATE case_images SET kind = 'report' WHERE kind IN ('before', 'after');
    UPDATE cases SET hold_reason = NULL WHERE hold_reason IN ('waiting_parts', 'waiting_customer');

    -- a case is continued by one case at most (unique in DropLeftovers). The app cannot make two; if a race ever
    -- did, the first one keeps the link
    UPDATE cases AS c
    SET previous_case_id = NULL
    WHERE EXISTS (SELECT 1 FROM cases x WHERE x.previous_case_id = c.previous_case_id AND x.id < c.id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE asset_change_lists DROP CONSTRAINT fk_asset_change_lists_buildings_building_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE assets DROP CONSTRAINT fk_assets_assets_replaces_asset_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE audit_logs DROP CONSTRAINT fk_audit_logs_admins_admin_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE case_categories DROP CONSTRAINT fk_case_categories_priority_levels_default_priority_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE case_checklists DROP CONSTRAINT fk_case_checklists_case_categories_category_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE customers DROP CONSTRAINT fk_customers_rooms_room_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE maintenance_triggers DROP CONSTRAINT fk_maintenance_triggers_frequency_types_frequency_type_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    DROP TABLE asset_replacement_requests;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    DROP TABLE case_third_parties;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE maintenance_work_order_details DROP CONSTRAINT ck_maintenance_work_order_details_end_date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    DROP INDEX ix_maintenance_triggers_frequency_type_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE maintenance_triggers DROP CONSTRAINT ck_maintenance_triggers_frequency;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE maintenance_triggers DROP CONSTRAINT ck_maintenance_triggers_lead_days;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    DROP INDEX ix_customers_room_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    DROP INDEX ix_cases_previous_case_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP CONSTRAINT ck_cases_assessment_recommendation;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP CONSTRAINT ck_cases_estimated_completion_hours;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP CONSTRAINT ck_cases_hold_reason;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE case_images DROP CONSTRAINT ck_case_images_kind;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    DROP INDEX ix_case_checklists_category_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    DROP INDEX ix_case_categories_default_priority_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    DROP INDEX ix_audit_logs_admin_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    DROP INDEX ix_assets_replaces_asset_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE asset_types DROP CONSTRAINT ck_asset_types_expected_life_years;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    DROP INDEX ix_asset_change_lists_building_id_status;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    DELETE FROM audit_log_target_operations AS o
    WHERE o.id IN (4, 11) AND NOT EXISTS (SELECT 1 FROM audit_logs a WHERE a.operation_id = o.id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE rooms DROP COLUMN is_common_area;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE maintenance_work_order_details DROP COLUMN end_date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE maintenance_work_order_details DROP COLUMN start_date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE maintenance_triggers DROP COLUMN frequency;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE maintenance_triggers DROP COLUMN frequency_type_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE maintenance_triggers DROP COLUMN lead_days;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE customers DROP COLUMN room_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE checklist_tasks DROP COLUMN description;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP COLUMN assessment_recommendation;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP COLUMN estimated_completion_hours;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP COLUMN hold_until;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP COLUMN is_survey;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP COLUMN made_safe_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP COLUMN parts_used;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP COLUMN reassigned_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP COLUMN replacement_model;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP COLUMN replacement_serial;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases DROP COLUMN root_cause;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE case_images DROP COLUMN notes;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE case_checklists DROP COLUMN category_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE case_categories DROP COLUMN default_priority_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE case_categories DROP COLUMN is_emergency;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE case_categories DROP COLUMN photo_required;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE audit_logs DROP COLUMN admin_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE assets DROP COLUMN replaces_asset_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE asset_types DROP COLUMN expected_life_years;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE asset_change_lists DROP COLUMN building_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE ai_conversations DROP COLUMN context_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE audit_logs ALTER COLUMN account_id SET NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    CREATE UNIQUE INDEX ix_cases_previous_case_id ON cases (previous_case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE cases ADD CONSTRAINT ck_cases_hold_reason CHECK (hold_reason IN ('waiting_staff_decision', 'waiting_third_party'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    ALTER TABLE case_images ADD CONSTRAINT ck_case_images_kind CHECK (kind IN ('report', 'assessment'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202161746_DropLeftovers') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261202161746_DropLeftovers', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE TABLE case_alerts (
        case_id bigint NOT NULL,
        kind character varying(32) NOT NULL,
        sent_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_case_alerts PRIMARY KEY (case_id, kind),
        CONSTRAINT ck_case_alerts_kind CHECK (kind IN ('sla_warning', 'sla_overdue', 'accept_reminder', 'backup_alert', 'manager_alert')),
        CONSTRAINT fk_case_alerts_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE TABLE case_not_fixed_reports (
        id bigint GENERATED ALWAYS AS IDENTITY,
        case_id bigint NOT NULL,
        reason character varying(500) NOT NULL,
        reported_at timestamp with time zone NOT NULL,
        answer character varying(32),
        answer_note character varying(500),
        answered_by_id bigint,
        answered_at timestamp with time zone,
        CONSTRAINT pk_case_not_fixed_reports PRIMARY KEY (id),
        CONSTRAINT ck_case_not_fixed_reports_answer CHECK (answer IN ('reopened', 'declined')),
        CONSTRAINT ck_case_not_fixed_reports_answered CHECK ((answer IS NULL) = (answered_at IS NULL)),
        CONSTRAINT fk_case_not_fixed_reports_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE,
        CONSTRAINT fk_case_not_fixed_reports_staff_answered_by_id FOREIGN KEY (answered_by_id) REFERENCES staff (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE TABLE case_outside_requests (
        id bigint GENERATED ALWAYS AS IDENTITY,
        case_id bigint NOT NULL,
        requested_by_id bigint,
        description character varying(1000),
        reason character varying(1000),
        requested_at timestamp with time zone,
        handed_over_by_id bigint,
        handed_over_at timestamp with time zone,
        created_at timestamp with time zone NOT NULL DEFAULT (now()),
        updated_at timestamp with time zone NOT NULL DEFAULT (now()),
        CONSTRAINT pk_case_outside_requests PRIMARY KEY (id),
        CONSTRAINT ck_case_outside_requests_moment CHECK (requested_at IS NOT NULL OR handed_over_at IS NOT NULL),
        CONSTRAINT ck_case_outside_requests_request CHECK (requested_at IS NULL OR (description IS NOT NULL AND reason IS NOT NULL)),
        CONSTRAINT fk_case_outside_requests_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE,
        CONSTRAINT fk_case_outside_requests_staff_handed_over_by_id FOREIGN KEY (handed_over_by_id) REFERENCES staff (id) ON DELETE RESTRICT,
        CONSTRAINT fk_case_outside_requests_technicians_requested_by_id FOREIGN KEY (requested_by_id) REFERENCES technicians (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE TABLE case_ratings (
        case_id bigint NOT NULL,
        stars integer NOT NULL,
        comment character varying(500),
        rated_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_case_ratings PRIMARY KEY (case_id),
        CONSTRAINT ck_case_ratings_stars CHECK (stars BETWEEN 1 AND 5),
        CONSTRAINT fk_case_ratings_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE TABLE incident_reports (
        case_id bigint NOT NULL,
        damage character varying(1000) NOT NULL,
        lessons character varying(1000) NOT NULL,
        follow_up character varying(32) NOT NULL,
        reported_by_id bigint,
        reported_at timestamp with time zone NOT NULL,
        CONSTRAINT pk_incident_reports PRIMARY KEY (case_id),
        CONSTRAINT ck_incident_reports_follow_up CHECK (follow_up IN ('none', 'preventive_plan', 'replacement_review')),
        CONSTRAINT fk_incident_reports_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE,
        CONSTRAINT fk_incident_reports_staff_reported_by_id FOREIGN KEY (reported_by_id) REFERENCES staff (id) ON DELETE RESTRICT
    );
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE INDEX ix_case_not_fixed_reports_answered_by_id ON case_not_fixed_reports (answered_by_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE INDEX ix_case_not_fixed_reports_case_id ON case_not_fixed_reports (case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE UNIQUE INDEX ix_case_not_fixed_reports_open ON case_not_fixed_reports (case_id) WHERE answer IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE INDEX ix_case_outside_requests_case_id ON case_outside_requests (case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE INDEX ix_case_outside_requests_handed_over_by_id ON case_outside_requests (handed_over_by_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE INDEX ix_case_outside_requests_requested_by_id ON case_outside_requests (requested_by_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE INDEX ix_incident_reports_reported_by_id ON incident_reports (reported_by_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    ALTER TABLE case_alerts ENABLE ROW LEVEL SECURITY;
    ALTER TABLE case_outside_requests ENABLE ROW LEVEL SECURITY;
    ALTER TABLE case_not_fixed_reports ENABLE ROW LEVEL SECURITY;
    ALTER TABLE incident_reports ENABLE ROW LEVEL SECURITY;
    ALTER TABLE case_ratings ENABLE ROW LEVEL SECURITY;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    CREATE TABLE case_sheets_copied (
        case_id                 bigint PRIMARY KEY REFERENCES cases (id) ON DELETE CASCADE,
        sla_warned_at           timestamptz,
        sla_overdue_notified_at timestamptz,
        accept_reminded_at      timestamptz,
        backup_alerted_at       timestamptz,
        manager_alerted_at      timestamptz,
        not_fixed_at            timestamptz
    );
    ALTER TABLE case_sheets_copied ENABLE ROW LEVEL SECURITY;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    LOCK TABLE cases IN SHARE ROW EXCLUSIVE MODE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    INSERT INTO case_alerts (case_id, kind, sent_at)
    SELECT x.case_id, x.kind, x.now_at
    FROM (SELECT c.id AS case_id, v.kind, v.now_at, v.copied_at
    FROM cases AS c
    LEFT JOIN case_sheets_copied AS s ON s.case_id = c.id
    CROSS JOIN LATERAL (VALUES
        ('sla_warning',     c.sla_warned_at,           s.sla_warned_at),
        ('sla_overdue',     c.sla_overdue_notified_at, s.sla_overdue_notified_at),
        ('accept_reminder', c.accept_reminded_at,      s.accept_reminded_at),
        ('backup_alert',    c.backup_alerted_at,       s.backup_alerted_at),
        ('manager_alert',   c.manager_alerted_at,      s.manager_alerted_at)
    ) AS v(kind, now_at, copied_at)
    WHERE v.now_at IS DISTINCT FROM v.copied_at) AS x
    WHERE x.now_at IS NOT NULL
    ON CONFLICT (case_id, kind) DO UPDATE SET sent_at = GREATEST(case_alerts.sent_at, EXCLUDED.sent_at);

    DELETE FROM case_alerts AS a
    USING (SELECT c.id AS case_id, v.kind, v.now_at, v.copied_at
    FROM cases AS c
    LEFT JOIN case_sheets_copied AS s ON s.case_id = c.id
    CROSS JOIN LATERAL (VALUES
        ('sla_warning',     c.sla_warned_at,           s.sla_warned_at),
        ('sla_overdue',     c.sla_overdue_notified_at, s.sla_overdue_notified_at),
        ('accept_reminder', c.accept_reminded_at,      s.accept_reminded_at),
        ('backup_alert',    c.backup_alerted_at,       s.backup_alerted_at),
        ('manager_alert',   c.manager_alerted_at,      s.manager_alerted_at)
    ) AS v(kind, now_at, copied_at)
    WHERE v.now_at IS DISTINCT FROM v.copied_at) AS x
    WHERE a.case_id = x.case_id AND a.kind = x.kind AND x.now_at IS NULL AND a.sent_at = x.copied_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    INSERT INTO case_outside_requests (case_id, requested_by_id, description, reason, requested_at)
    SELECT c.id,
           (SELECT h.changed_by_id
            FROM case_status_history h JOIN technicians t ON t.id = h.changed_by_id
            WHERE h.case_id = c.id AND h.changed_at = c.assessed_at
            LIMIT 1),
           COALESCE(c.assessment_condition, ''), COALESCE(c.assessment_cause, ''), c.assessed_at
    FROM cases AS c
    WHERE c.assessed_at IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM case_outside_requests r WHERE r.case_id = c.id AND r.requested_at = c.assessed_at);

    -- a hand-over answers the request before it
    UPDATE case_outside_requests AS r
    SET handed_over_at = c.outsourced_at,
        handed_over_by_id = (SELECT h.changed_by_id
                             FROM case_status_history h JOIN staff s ON s.id = h.changed_by_id
                             WHERE h.case_id = c.id AND h.changed_at = c.outsourced_at
                             LIMIT 1)
    FROM cases AS c
    WHERE c.id = r.case_id AND c.outsourced_at IS NOT NULL AND r.handed_over_at IS NULL
      AND r.id = (SELECT x.id FROM case_outside_requests x
                  WHERE x.case_id = c.id AND x.requested_at <= c.outsourced_at
                  ORDER BY x.requested_at DESC, x.id DESC
                  LIMIT 1)
      AND NOT EXISTS (SELECT 1 FROM case_outside_requests x WHERE x.case_id = c.id AND x.handed_over_at = c.outsourced_at);

    -- or stands alone
    INSERT INTO case_outside_requests (case_id, handed_over_by_id, handed_over_at)
    SELECT c.id,
           (SELECT h.changed_by_id
            FROM case_status_history h JOIN staff s ON s.id = h.changed_by_id
            WHERE h.case_id = c.id AND h.changed_at = c.outsourced_at
            LIMIT 1),
           c.outsourced_at
    FROM cases AS c
    WHERE c.outsourced_at IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM case_outside_requests r WHERE r.case_id = c.id AND r.handed_over_at = c.outsourced_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    UPDATE case_not_fixed_reports AS r
    SET answer = CASE WHEN h.changed_at IS NULL THEN 'declined' ELSE 'reopened' END,
        answered_at = COALESCE(h.changed_at, c.updated_at),
        answered_by_id = (SELECT st.id FROM staff st WHERE st.id = h.changed_by_id)
    FROM cases AS c
    JOIN case_sheets_copied AS s ON s.case_id = c.id
    LEFT JOIN LATERAL (
        SELECT x.changed_at, x.changed_by_id
        FROM case_status_history x
        WHERE x.case_id = c.id AND x.changed_at >= s.not_fixed_at
          AND x.new_status_id = (SELECT id FROM case_statuses WHERE name = 'reopened')
        ORDER BY x.changed_at
        LIMIT 1) AS h ON true
    WHERE r.case_id = c.id AND r.answer IS NULL AND r.reported_at = s.not_fixed_at
      AND c.not_fixed_at IS DISTINCT FROM s.not_fixed_at;

    -- DO NOTHING: both APIs took a report of the same case; the open one stays
    INSERT INTO case_not_fixed_reports (case_id, reason, reported_at)
    SELECT c.id, COALESCE(c.not_fixed_reason, ''), c.not_fixed_at
    FROM cases AS c
    WHERE c.not_fixed_at IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM case_not_fixed_reports r WHERE r.case_id = c.id AND r.reported_at = c.not_fixed_at)
    ON CONFLICT DO NOTHING;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    INSERT INTO incident_reports (case_id, damage, lessons, follow_up, reported_at)
    SELECT c.id, COALESCE(c.incident_damage, ''), COALESCE(c.incident_lessons, ''), COALESCE(c.incident_follow_up, 'none'),
           c.incident_reported_at
    FROM cases AS c
    WHERE c.incident_reported_at IS NOT NULL
    ON CONFLICT (case_id) DO UPDATE
    SET damage = EXCLUDED.damage, lessons = EXCLUDED.lessons, follow_up = EXCLUDED.follow_up,
        reported_by_id = NULL, reported_at = EXCLUDED.reported_at
    WHERE EXCLUDED.reported_at > incident_reports.reported_at;

    INSERT INTO case_ratings (case_id, stars, comment, rated_at)
    SELECT c.id, c.rating_stars, c.rating_comment, COALESCE(c.rated_at, c.closed_at, c.updated_at)
    FROM cases AS c
    WHERE c.rating_stars IS NOT NULL
    ON CONFLICT (case_id) DO NOTHING;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    DELETE FROM case_sheets_copied;
    INSERT INTO case_sheets_copied
    SELECT id, sla_warned_at, sla_overdue_notified_at, accept_reminded_at, backup_alerted_at, manager_alerted_at, not_fixed_at
    FROM cases
    WHERE num_nonnulls(sla_warned_at, sla_overdue_notified_at, accept_reminded_at, backup_alerted_at,
                       manager_alerted_at, not_fixed_at) > 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164011_AddCaseSheets') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261202164011_AddCaseSheets', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    LOCK TABLE cases IN SHARE ROW EXCLUSIVE MODE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    INSERT INTO case_alerts (case_id, kind, sent_at)
    SELECT x.case_id, x.kind, x.now_at
    FROM (SELECT c.id AS case_id, v.kind, v.now_at, v.copied_at
    FROM cases AS c
    LEFT JOIN case_sheets_copied AS s ON s.case_id = c.id
    CROSS JOIN LATERAL (VALUES
        ('sla_warning',     c.sla_warned_at,           s.sla_warned_at),
        ('sla_overdue',     c.sla_overdue_notified_at, s.sla_overdue_notified_at),
        ('accept_reminder', c.accept_reminded_at,      s.accept_reminded_at),
        ('backup_alert',    c.backup_alerted_at,       s.backup_alerted_at),
        ('manager_alert',   c.manager_alerted_at,      s.manager_alerted_at)
    ) AS v(kind, now_at, copied_at)
    WHERE v.now_at IS DISTINCT FROM v.copied_at) AS x
    WHERE x.now_at IS NOT NULL
    ON CONFLICT (case_id, kind) DO UPDATE SET sent_at = GREATEST(case_alerts.sent_at, EXCLUDED.sent_at);

    DELETE FROM case_alerts AS a
    USING (SELECT c.id AS case_id, v.kind, v.now_at, v.copied_at
    FROM cases AS c
    LEFT JOIN case_sheets_copied AS s ON s.case_id = c.id
    CROSS JOIN LATERAL (VALUES
        ('sla_warning',     c.sla_warned_at,           s.sla_warned_at),
        ('sla_overdue',     c.sla_overdue_notified_at, s.sla_overdue_notified_at),
        ('accept_reminder', c.accept_reminded_at,      s.accept_reminded_at),
        ('backup_alert',    c.backup_alerted_at,       s.backup_alerted_at),
        ('manager_alert',   c.manager_alerted_at,      s.manager_alerted_at)
    ) AS v(kind, now_at, copied_at)
    WHERE v.now_at IS DISTINCT FROM v.copied_at) AS x
    WHERE a.case_id = x.case_id AND a.kind = x.kind AND x.now_at IS NULL AND a.sent_at = x.copied_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    INSERT INTO case_outside_requests (case_id, requested_by_id, description, reason, requested_at)
    SELECT c.id,
           (SELECT h.changed_by_id
            FROM case_status_history h JOIN technicians t ON t.id = h.changed_by_id
            WHERE h.case_id = c.id AND h.changed_at = c.assessed_at
            LIMIT 1),
           COALESCE(c.assessment_condition, ''), COALESCE(c.assessment_cause, ''), c.assessed_at
    FROM cases AS c
    WHERE c.assessed_at IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM case_outside_requests r WHERE r.case_id = c.id AND r.requested_at = c.assessed_at);

    -- a hand-over answers the request before it
    UPDATE case_outside_requests AS r
    SET handed_over_at = c.outsourced_at,
        handed_over_by_id = (SELECT h.changed_by_id
                             FROM case_status_history h JOIN staff s ON s.id = h.changed_by_id
                             WHERE h.case_id = c.id AND h.changed_at = c.outsourced_at
                             LIMIT 1)
    FROM cases AS c
    WHERE c.id = r.case_id AND c.outsourced_at IS NOT NULL AND r.handed_over_at IS NULL
      AND r.id = (SELECT x.id FROM case_outside_requests x
                  WHERE x.case_id = c.id AND x.requested_at <= c.outsourced_at
                  ORDER BY x.requested_at DESC, x.id DESC
                  LIMIT 1)
      AND NOT EXISTS (SELECT 1 FROM case_outside_requests x WHERE x.case_id = c.id AND x.handed_over_at = c.outsourced_at);

    -- or stands alone
    INSERT INTO case_outside_requests (case_id, handed_over_by_id, handed_over_at)
    SELECT c.id,
           (SELECT h.changed_by_id
            FROM case_status_history h JOIN staff s ON s.id = h.changed_by_id
            WHERE h.case_id = c.id AND h.changed_at = c.outsourced_at
            LIMIT 1),
           c.outsourced_at
    FROM cases AS c
    WHERE c.outsourced_at IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM case_outside_requests r WHERE r.case_id = c.id AND r.handed_over_at = c.outsourced_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    UPDATE case_not_fixed_reports AS r
    SET answer = CASE WHEN h.changed_at IS NULL THEN 'declined' ELSE 'reopened' END,
        answered_at = COALESCE(h.changed_at, c.updated_at),
        answered_by_id = (SELECT st.id FROM staff st WHERE st.id = h.changed_by_id)
    FROM cases AS c
    JOIN case_sheets_copied AS s ON s.case_id = c.id
    LEFT JOIN LATERAL (
        SELECT x.changed_at, x.changed_by_id
        FROM case_status_history x
        WHERE x.case_id = c.id AND x.changed_at >= s.not_fixed_at
          AND x.new_status_id = (SELECT id FROM case_statuses WHERE name = 'reopened')
        ORDER BY x.changed_at
        LIMIT 1) AS h ON true
    WHERE r.case_id = c.id AND r.answer IS NULL AND r.reported_at = s.not_fixed_at
      AND c.not_fixed_at IS DISTINCT FROM s.not_fixed_at;

    -- DO NOTHING: both APIs took a report of the same case; the open one stays
    INSERT INTO case_not_fixed_reports (case_id, reason, reported_at)
    SELECT c.id, COALESCE(c.not_fixed_reason, ''), c.not_fixed_at
    FROM cases AS c
    WHERE c.not_fixed_at IS NOT NULL
      AND NOT EXISTS (SELECT 1 FROM case_not_fixed_reports r WHERE r.case_id = c.id AND r.reported_at = c.not_fixed_at)
    ON CONFLICT DO NOTHING;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    INSERT INTO incident_reports (case_id, damage, lessons, follow_up, reported_at)
    SELECT c.id, COALESCE(c.incident_damage, ''), COALESCE(c.incident_lessons, ''), COALESCE(c.incident_follow_up, 'none'),
           c.incident_reported_at
    FROM cases AS c
    WHERE c.incident_reported_at IS NOT NULL
    ON CONFLICT (case_id) DO UPDATE
    SET damage = EXCLUDED.damage, lessons = EXCLUDED.lessons, follow_up = EXCLUDED.follow_up,
        reported_by_id = NULL, reported_at = EXCLUDED.reported_at
    WHERE EXCLUDED.reported_at > incident_reports.reported_at;

    INSERT INTO case_ratings (case_id, stars, comment, rated_at)
    SELECT c.id, c.rating_stars, c.rating_comment, COALESCE(c.rated_at, c.closed_at, c.updated_at)
    FROM cases AS c
    WHERE c.rating_stars IS NOT NULL
    ON CONFLICT (case_id) DO NOTHING;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    DROP TABLE case_sheets_copied;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP CONSTRAINT ck_cases_incident_follow_up;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP CONSTRAINT ck_cases_rating_stars;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN accept_reminded_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN assessed_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN assessment_cause;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN assessment_condition;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN backup_alerted_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN incident_damage;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN incident_follow_up;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN incident_lessons;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN incident_reported_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN manager_alerted_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN not_fixed_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN not_fixed_reason;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN outsourced_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN rated_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN rating_comment;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN rating_stars;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN sla_overdue_notified_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    ALTER TABLE cases DROP COLUMN sla_warned_at;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202164018_DropCaseSheetColumns') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261202164018_DropCaseSheetColumns', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    DROP INDEX ix_audit_logs_target_type_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    ALTER TABLE notifications ADD case_id bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    ALTER TABLE maintenance_work_order_details ADD asset_type_id bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    ALTER TABLE costs ADD kind character varying(32) NOT NULL DEFAULT 'other';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    ALTER TABLE case_status_history ADD event_type character varying(32) NOT NULL DEFAULT 'status_change';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    ALTER TABLE audit_logs ADD target_id bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    CREATE INDEX ix_notifications_case_id ON notifications (case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    CREATE INDEX ix_maintenance_work_order_details_asset_type_id ON maintenance_work_order_details (asset_type_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    ALTER TABLE costs ADD CONSTRAINT ck_costs_kind CHECK (kind IN ('other', 'labour'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    ALTER TABLE case_status_history ADD CONSTRAINT ck_case_status_history_event_type CHECK (event_type IN ('status_change', 'deadline_moved', 'not_an_emergency', 'outside_requested', 'handed_over', 'log_third_party', 'log_workaround', 'log_customer_update', 'log_other'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    CREATE INDEX ix_audit_logs_target_type_id_target_id ON audit_logs (target_type_id, target_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    ALTER TABLE maintenance_work_order_details ADD CONSTRAINT fk_maintenance_work_order_details_asset_types_asset_type_id FOREIGN KEY (asset_type_id) REFERENCES asset_types (id) ON DELETE RESTRICT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    ALTER TABLE notifications ADD CONSTRAINT fk_notifications_cases_case_id FOREIGN KEY (case_id) REFERENCES cases (id) ON DELETE CASCADE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    UPDATE maintenance_work_order_details AS d
    SET asset_type_id = (SELECT a.type_id
                         FROM maintenance_work_order_assets x JOIN assets a ON a.id = x.asset_id
                         WHERE x.work_order_detail_id = d.id
                         GROUP BY a.type_id
                         ORDER BY count(*) DESC, a.type_id
                         LIMIT 1)
    WHERE NOT EXISTS (SELECT 1
                      FROM maintenance_work_order_assets x JOIN assets a ON a.id = x.asset_id
                      WHERE x.work_order_detail_id = d.id AND a.type_id = d.asset_type_id)
      AND EXISTS (SELECT 1 FROM maintenance_work_order_assets x WHERE x.work_order_detail_id = d.id);

    UPDATE maintenance_work_order_details
    SET asset_type_id = (SELECT min(id) FROM asset_types)
    WHERE asset_type_id IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    UPDATE audit_logs
    SET target_id = COALESCE(
        substring(COALESCE(new_value, old_value) from '^\{"id":(\d{1,18})[,}]'),
        substring(COALESCE(new_value, old_value) from '^\{"code":"C[SL]-(\d{1,18})"'))::bigint
    WHERE target_id IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    UPDATE notifications AS n
    SET case_id = c.id
    FROM cases AS c
    WHERE n.case_id IS NULL AND c.id = substring(n.details from '\mCS-(\d{6,18})\M')::bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    UPDATE case_status_history AS h
    SET event_type = x.event_type
    FROM (SELECT id,
                 CASE
                     WHEN reason LIKE 'Not an emergency%' THEN 'not_an_emergency'
                     WHEN on_hold AND reason LIKE 'Needs the staff''s decision%' THEN 'outside_requested'
                     WHEN on_hold AND reason LIKE 'Handed to an outside party%' THEN 'handed_over'
                     WHEN kept AND reason LIKE 'Deadline moved%' THEN 'deadline_moved'
                     WHEN kept AND reason LIKE 'Third party called: %' THEN 'log_third_party'
                     WHEN kept AND reason LIKE 'Temporary measure: %' THEN 'log_workaround'
                     WHEN kept AND reason LIKE 'Update for the customer: %' THEN 'log_customer_update'
                     WHEN kept AND reason LIKE 'Note: %' THEN 'log_other'
                 END AS event_type
          FROM (SELECT r.id, r.reason,
                       s.name = 'on_hold' AS on_hold,
                       r.new_status_id = LAG(r.new_status_id) OVER (PARTITION BY r.case_id ORDER BY r.changed_at, r.id) AS kept
                FROM case_status_history r JOIN case_statuses s ON s.id = r.new_status_id) AS rows) AS x
    WHERE h.id = x.id AND x.event_type IS NOT NULL AND h.event_type = 'status_change';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    UPDATE costs SET kind = 'labour'
    WHERE kind = 'other' AND name = 'Labour' AND receipt_code IS NULL AND receipt_image IS NULL AND added_by_id IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    UPDATE accounts SET email = username || '@no-email.invalid' WHERE email IS NULL OR btrim(email) = '';

    UPDATE maintenance_triggers AS p
    SET name = left(COALESCE(
        (SELECT concat_ws(' · ', c.name, b.name)
         FROM maintenance_work_order_details d
         JOIN case_checklists c ON c.id = d.checklist_id
         LEFT JOIN maintenance_work_order_assets x ON x.work_order_detail_id = d.id
         LEFT JOIN assets a ON a.id = x.asset_id
         LEFT JOIN rooms r ON r.id = a.room_id
         LEFT JOIN floors f ON f.id = r.floor_id
         LEFT JOIN buildings b ON b.id = f.building_id
         WHERE d.trigger_id = p.id
         ORDER BY d.id, b.name
         LIMIT 1), 'Maintenance plan'), 120)
    WHERE p.name IS NULL OR btrim(p.name) = '';

    UPDATE maintenance_triggers AS p
    SET start_date = LEAST(
        COALESCE((SELECT min(x.start_time)
                  FROM maintenance_work_order_details d
                  JOIN maintenance_work_order_assets x ON x.work_order_detail_id = d.id
                  WHERE d.trigger_id = p.id), p.created_at::date),
        p.end_date)
    WHERE p.start_date IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    DO $default$
    DECLARE
        first_type bigint := (SELECT min(id) FROM asset_types);
    BEGIN
        IF first_type IS NOT NULL THEN
            EXECUTE format('ALTER TABLE maintenance_work_order_details ALTER COLUMN asset_type_id SET DEFAULT %s', first_type);
        END IF;
    END
    $default$;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202249_AddLinksAndTypes') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261202202249_AddLinksAndTypes', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    UPDATE maintenance_work_order_details AS d
    SET asset_type_id = (SELECT a.type_id
                         FROM maintenance_work_order_assets x JOIN assets a ON a.id = x.asset_id
                         WHERE x.work_order_detail_id = d.id
                         GROUP BY a.type_id
                         ORDER BY count(*) DESC, a.type_id
                         LIMIT 1)
    WHERE NOT EXISTS (SELECT 1
                      FROM maintenance_work_order_assets x JOIN assets a ON a.id = x.asset_id
                      WHERE x.work_order_detail_id = d.id AND a.type_id = d.asset_type_id)
      AND EXISTS (SELECT 1 FROM maintenance_work_order_assets x WHERE x.work_order_detail_id = d.id);

    UPDATE maintenance_work_order_details
    SET asset_type_id = (SELECT min(id) FROM asset_types)
    WHERE asset_type_id IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    UPDATE audit_logs
    SET target_id = COALESCE(
        substring(COALESCE(new_value, old_value) from '^\{"id":(\d{1,18})[,}]'),
        substring(COALESCE(new_value, old_value) from '^\{"code":"C[SL]-(\d{1,18})"'))::bigint
    WHERE target_id IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    UPDATE notifications AS n
    SET case_id = c.id
    FROM cases AS c
    WHERE n.case_id IS NULL AND c.id = substring(n.details from '\mCS-(\d{6,18})\M')::bigint;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    UPDATE case_status_history AS h
    SET event_type = x.event_type
    FROM (SELECT id,
                 CASE
                     WHEN reason LIKE 'Not an emergency%' THEN 'not_an_emergency'
                     WHEN on_hold AND reason LIKE 'Needs the staff''s decision%' THEN 'outside_requested'
                     WHEN on_hold AND reason LIKE 'Handed to an outside party%' THEN 'handed_over'
                     WHEN kept AND reason LIKE 'Deadline moved%' THEN 'deadline_moved'
                     WHEN kept AND reason LIKE 'Third party called: %' THEN 'log_third_party'
                     WHEN kept AND reason LIKE 'Temporary measure: %' THEN 'log_workaround'
                     WHEN kept AND reason LIKE 'Update for the customer: %' THEN 'log_customer_update'
                     WHEN kept AND reason LIKE 'Note: %' THEN 'log_other'
                 END AS event_type
          FROM (SELECT r.id, r.reason,
                       s.name = 'on_hold' AS on_hold,
                       r.new_status_id = LAG(r.new_status_id) OVER (PARTITION BY r.case_id ORDER BY r.changed_at, r.id) AS kept
                FROM case_status_history r JOIN case_statuses s ON s.id = r.new_status_id) AS rows) AS x
    WHERE h.id = x.id AND x.event_type IS NOT NULL AND h.event_type = 'status_change';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    UPDATE costs SET kind = 'labour'
    WHERE kind = 'other' AND name = 'Labour' AND receipt_code IS NULL AND receipt_image IS NULL AND added_by_id IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    UPDATE accounts SET email = username || '@no-email.invalid' WHERE email IS NULL OR btrim(email) = '';

    UPDATE maintenance_triggers AS p
    SET name = left(COALESCE(
        (SELECT concat_ws(' · ', c.name, b.name)
         FROM maintenance_work_order_details d
         JOIN case_checklists c ON c.id = d.checklist_id
         LEFT JOIN maintenance_work_order_assets x ON x.work_order_detail_id = d.id
         LEFT JOIN assets a ON a.id = x.asset_id
         LEFT JOIN rooms r ON r.id = a.room_id
         LEFT JOIN floors f ON f.id = r.floor_id
         LEFT JOIN buildings b ON b.id = f.building_id
         WHERE d.trigger_id = p.id
         ORDER BY d.id, b.name
         LIMIT 1), 'Maintenance plan'), 120)
    WHERE p.name IS NULL OR btrim(p.name) = '';

    UPDATE maintenance_triggers AS p
    SET start_date = LEAST(
        COALESCE((SELECT min(x.start_time)
                  FROM maintenance_work_order_details d
                  JOIN maintenance_work_order_assets x ON x.work_order_detail_id = d.id
                  WHERE d.trigger_id = p.id), p.created_at::date),
        p.end_date)
    WHERE p.start_date IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    ALTER TABLE maintenance_work_order_details ALTER COLUMN asset_type_id DROP DEFAULT;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    -- one primary staff member per building: an active one first, then the first account
    UPDATE staff_building_assignments AS s
    SET is_primary = false
    FROM (SELECT x.staff_id, x.building_id,
                 row_number() OVER (PARTITION BY x.building_id ORDER BY (a.status = 'active') DESC, x.staff_id) AS place
          FROM staff_building_assignments x JOIN accounts a ON a.id = x.staff_id
          WHERE x.is_primary) AS p
    WHERE p.staff_id = s.staff_id AND p.building_id = s.building_id AND p.place > 1;

    -- no case links to itself
    UPDATE cases SET previous_case_id = NULL WHERE previous_case_id = id;
    UPDATE cases SET merged_into_case_id = NULL WHERE merged_into_case_id = id;
    UPDATE case_tasks SET repair_case_id = NULL WHERE repair_case_id = case_id;

    -- a repair case comes from one task: the first keeps the link
    UPDATE case_tasks AS t SET repair_case_id = NULL
    WHERE EXISTS (SELECT 1 FROM case_tasks x WHERE x.repair_case_id = t.repair_case_id AND x.id < t.id);

    -- who finished a task and when go together
    UPDATE case_tasks SET done_at = updated_at WHERE done_by IS NOT NULL AND done_at IS NULL;
    UPDATE case_tasks SET done_by = 'technician' WHERE done_by IS NULL AND done_at IS NOT NULL;

    -- an unknown AI feature was shown as the chat
    UPDATE ai_conversations SET context_type = 'chat'
    WHERE context_type NOT IN ('case_request', 'chat', 'technician_suggestion');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    DROP INDEX ix_rooms_floor_id_room_number;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    ALTER TABLE maintenance_triggers DROP CONSTRAINT ck_maintenance_triggers_dates;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    DROP INDEX ix_floors_building_id_floor_number;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    DROP INDEX ix_case_tasks_repair_case_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    DROP INDEX ix_buildings_name;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    DROP INDEX ix_assets_room_id_name;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    ALTER TABLE maintenance_work_order_details ALTER COLUMN asset_type_id SET NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    ALTER TABLE maintenance_triggers ALTER COLUMN start_date SET NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    ALTER TABLE maintenance_triggers ALTER COLUMN name SET NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    ALTER TABLE accounts ALTER COLUMN email SET NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    CREATE UNIQUE INDEX ix_staff_building_assignments_primary ON staff_building_assignments (building_id) WHERE is_primary;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    CREATE UNIQUE INDEX ix_rooms_floor_id_room_number ON rooms (floor_id, room_number) WHERE deleted_at IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    ALTER TABLE maintenance_triggers ADD CONSTRAINT ck_maintenance_triggers_dates CHECK (end_date IS NULL OR end_date >= start_date);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    CREATE UNIQUE INDEX ix_floors_building_id_floor_number ON floors (building_id, floor_number) WHERE deleted_at IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    ALTER TABLE cases ADD CONSTRAINT ck_cases_merged_into_case CHECK (merged_into_case_id <> id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    ALTER TABLE cases ADD CONSTRAINT ck_cases_previous_case CHECK (previous_case_id <> id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    CREATE UNIQUE INDEX ix_case_tasks_repair_case_id ON case_tasks (repair_case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    ALTER TABLE case_tasks ADD CONSTRAINT ck_case_tasks_done CHECK ((done_by IS NULL) = (done_at IS NULL));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    ALTER TABLE case_tasks ADD CONSTRAINT ck_case_tasks_repair_case CHECK (repair_case_id <> case_id);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    CREATE UNIQUE INDEX ix_buildings_name ON buildings (name) WHERE deleted_at IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    CREATE UNIQUE INDEX ix_assets_room_id_name ON assets (room_id, name) WHERE retired_at IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    ALTER TABLE ai_conversations ADD CONSTRAINT ck_ai_conversations_context_type CHECK (context_type IN ('case_request', 'chat', 'technician_suggestion'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261202202646_TightenConstraints') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261202202646_TightenConstraints', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261203002158_AddPendingEmergencyAlerts') THEN
    ALTER TABLE case_alerts DROP CONSTRAINT ck_case_alerts_kind;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261203002158_AddPendingEmergencyAlerts') THEN
    ALTER TABLE case_alerts ADD CONSTRAINT ck_case_alerts_kind CHECK (kind IN ('sla_warning', 'sla_overdue', 'accept_reminder', 'backup_alert', 'manager_alert', 'pending_staff_alert', 'pending_manager_alert'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261203002158_AddPendingEmergencyAlerts') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261203002158_AddPendingEmergencyAlerts', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261204041948_AddAccountTokenVersion') THEN
    ALTER TABLE accounts ADD token_version integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261204041948_AddAccountTokenVersion') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261204041948_AddAccountTokenVersion', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261209172126_RenameMaintenanceTables') THEN
    ALTER TABLE maintenance_triggers RENAME TO maintenance_plans;
    ALTER SEQUENCE maintenance_triggers_id_seq RENAME TO maintenance_plans_id_seq;
    ALTER TABLE maintenance_plans RENAME CONSTRAINT pk_maintenance_triggers TO pk_maintenance_plans;
    ALTER TABLE maintenance_plans RENAME CONSTRAINT ck_maintenance_triggers_dates TO ck_maintenance_plans_dates;
    ALTER TABLE maintenance_plans RENAME CONSTRAINT fk_maintenance_triggers_managers_approving_manager_id TO fk_maintenance_plans_managers_approving_manager_id;
    ALTER TABLE maintenance_plans RENAME CONSTRAINT fk_maintenance_triggers_staff_staff_id TO fk_maintenance_plans_staff_staff_id;
    ALTER TABLE maintenance_plans RENAME CONSTRAINT fk_maintenance_triggers_trigger_statuses_status_id TO fk_maintenance_plans_trigger_statuses_status_id;
    ALTER INDEX ix_maintenance_triggers_approving_manager_id RENAME TO ix_maintenance_plans_approving_manager_id;
    ALTER INDEX ix_maintenance_triggers_staff_id RENAME TO ix_maintenance_plans_staff_id;
    ALTER INDEX ix_maintenance_triggers_status_id RENAME TO ix_maintenance_plans_status_id;
    ALTER TABLE maintenance_work_order_details RENAME TO maintenance_triggers;
    ALTER SEQUENCE maintenance_work_order_details_id_seq RENAME TO maintenance_triggers_id_seq;
    ALTER TABLE maintenance_triggers RENAME COLUMN trigger_id TO plan_id;
    ALTER TABLE maintenance_triggers RENAME CONSTRAINT pk_maintenance_work_order_details TO pk_maintenance_triggers;
    ALTER TABLE maintenance_triggers RENAME CONSTRAINT ck_maintenance_work_order_details_estimated_hours TO ck_maintenance_triggers_estimated_hours;
    ALTER TABLE maintenance_triggers RENAME CONSTRAINT ck_maintenance_work_order_details_frequency TO ck_maintenance_triggers_frequency;
    ALTER TABLE maintenance_triggers RENAME CONSTRAINT ck_maintenance_work_order_details_lead_days TO ck_maintenance_triggers_lead_days;
    ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_work_order_details_asset_types_asset_type_id TO fk_maintenance_triggers_asset_types_asset_type_id;
    ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_work_order_details_case_checklists_checklist_id TO fk_maintenance_triggers_case_checklists_checklist_id;
    ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_work_order_details_frequency_types_frequency_ty TO fk_maintenance_triggers_frequency_types_frequency_type_id;
    ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_work_order_details_maintenance_triggers_trigger TO fk_maintenance_triggers_maintenance_plans_plan_id;
    ALTER TABLE maintenance_triggers RENAME CONSTRAINT fk_maintenance_work_order_details_priority_levels_priority_lev TO fk_maintenance_triggers_priority_levels_priority_level_id;
    ALTER INDEX ix_maintenance_work_order_details_asset_type_id RENAME TO ix_maintenance_triggers_asset_type_id;
    ALTER INDEX ix_maintenance_work_order_details_checklist_id RENAME TO ix_maintenance_triggers_checklist_id;
    ALTER INDEX ix_maintenance_work_order_details_frequency_type_id RENAME TO ix_maintenance_triggers_frequency_type_id;
    ALTER INDEX ix_maintenance_work_order_details_priority_level_id RENAME TO ix_maintenance_triggers_priority_level_id;
    ALTER INDEX ix_maintenance_work_order_details_trigger_id RENAME TO ix_maintenance_triggers_plan_id;
    ALTER TABLE maintenance_work_order_assets RENAME COLUMN work_order_detail_id TO trigger_id;
    ALTER TABLE maintenance_work_order_assets RENAME CONSTRAINT fk_maintenance_work_order_assets_maintenance_work_order_detail TO fk_maintenance_work_order_assets_maintenance_triggers_trigger;
    ALTER TABLE cases RENAME CONSTRAINT fk_cases_maintenance_work_order_details_trigger_work_order_id TO fk_cases_maintenance_triggers_trigger_work_order_id;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261209172126_RenameMaintenanceTables') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261209172126_RenameMaintenanceTables', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE rooms ADD kind character varying(32) NOT NULL DEFAULT 'leased';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE cases ADD affected_quantity integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE buildings ADD area_m2 numeric(10,2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE buildings ADD basement_floors integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE buildings ADD stair_count integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE buildings ADD year_in_use integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE assets ADD install_date date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE assets ADD model character varying(100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE assets ADD photo_path character varying(300);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE assets ADD quantity integer NOT NULL DEFAULT 1;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE assets ADD serial_number character varying(100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE assets ADD specs jsonb;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE assets ADD year_made integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_types ADD tracking character varying(32) NOT NULL DEFAULT 'item';
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_change_items ADD area_m2 numeric(10,2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_change_items ADD basement_floors integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_change_items ADD install_date date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_change_items ADD model character varying(100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_change_items ADD photo_path character varying(300);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_change_items ADD quantity integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_change_items ADD room_kind character varying(32);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_change_items ADD serial_number character varying(100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_change_items ADD specs jsonb;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_change_items ADD stair_count integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_change_items ADD year_in_use integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_change_items ADD year_made integer;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE rooms ADD CONSTRAINT ck_rooms_kind CHECK (kind IN ('leased', 'common', 'technical'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE buildings ADD CONSTRAINT ck_buildings_area_m2 CHECK (area_m2 IS NULL OR area_m2 > 0);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE buildings ADD CONSTRAINT ck_buildings_basement_floors CHECK (basement_floors IS NULL OR basement_floors BETWEEN 0 AND 10);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE buildings ADD CONSTRAINT ck_buildings_stair_count CHECK (stair_count IS NULL OR stair_count BETWEEN 0 AND 50);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE buildings ADD CONSTRAINT ck_buildings_year_in_use CHECK (year_in_use IS NULL OR year_in_use BETWEEN 1900 AND 2100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE assets ADD CONSTRAINT ck_assets_quantity CHECK (quantity BETWEEN 1 AND 100000);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE assets ADD CONSTRAINT ck_assets_year_made CHECK (year_made IS NULL OR year_made BETWEEN 1950 AND 2100);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    ALTER TABLE asset_types ADD CONSTRAINT ck_asset_types_tracking CHECK (tracking IN ('item', 'bulk'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221080443_AddAssetDetailsAndRoomKinds') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261221080443_AddAssetDetailsAndRoomKinds', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221085529_AddPlanAutoAddAssets') THEN
    ALTER TABLE maintenance_work_order_assets ADD auto_added boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221085529_AddPlanAutoAddAssets') THEN
    ALTER TABLE maintenance_plans ADD auto_add_assets boolean NOT NULL DEFAULT TRUE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261221085529_AddPlanAutoAddAssets') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261221085529_AddPlanAutoAddAssets', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261222054109_AddVersionsAndPlanDueDates') THEN
    ALTER TABLE maintenance_plans ADD version integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261222054109_AddVersionsAndPlanDueDates') THEN
    ALTER TABLE cases ADD missed_deadline_before boolean NOT NULL DEFAULT FALSE;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261222054109_AddVersionsAndPlanDueDates') THEN
    ALTER TABLE cases ADD plan_due_date date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261222054109_AddVersionsAndPlanDueDates') THEN
    ALTER TABLE cases ADD version integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261222054109_AddVersionsAndPlanDueDates') THEN
    ALTER TABLE asset_change_lists ADD version integer NOT NULL DEFAULT 0;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261222054109_AddVersionsAndPlanDueDates') THEN
    ALTER TABLE asset_change_items ADD target_updated_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261222054109_AddVersionsAndPlanDueDates') THEN
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (13, 'sign_in_failed');
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (14, 'account_locked');
    INSERT INTO audit_log_target_operations (id, name)
    VALUES (15, 'change_password');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261222054109_AddVersionsAndPlanDueDates') THEN
    UPDATE cases c SET plan_due_date = x.due
    FROM (SELECT id, due, row_number() OVER (PARTITION BY trigger_work_order_id, asset_id, due ORDER BY id) AS n
          FROM (SELECT id, trigger_work_order_id, asset_id,
                       substring(description from 'due ([0-9]{4}-[0-9]{2}-[0-9]{2}) \(plan #')::date AS due
                FROM cases WHERE trigger_work_order_id IS NOT NULL AND previous_case_id IS NULL) d
          WHERE due IS NOT NULL) x
    WHERE x.id = c.id AND x.n = 1;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261222054109_AddVersionsAndPlanDueDates') THEN
    CREATE UNIQUE INDEX ux_cases_trigger_asset_plan_due_date ON cases (trigger_work_order_id, asset_id, plan_due_date) WHERE plan_due_date IS NOT NULL AND previous_case_id IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261222054109_AddVersionsAndPlanDueDates') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261222054109_AddVersionsAndPlanDueDates', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051551_AddFloorPlansAreasAndProductionDates') THEN
    ALTER TABLE rooms ADD area_m2 numeric(10,2);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051551_AddFloorPlansAreasAndProductionDates') THEN
    ALTER TABLE floors ADD plan_path character varying(300);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051551_AddFloorPlansAreasAndProductionDates') THEN
    ALTER TABLE assets ADD production_date date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051551_AddFloorPlansAreasAndProductionDates') THEN
    ALTER TABLE asset_change_items ADD production_date date;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051551_AddFloorPlansAreasAndProductionDates') THEN
    ALTER TABLE rooms ADD CONSTRAINT ck_rooms_area_m2 CHECK (area_m2 IS NULL OR area_m2 > 0);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051551_AddFloorPlansAreasAndProductionDates') THEN
    ALTER TABLE assets ADD CONSTRAINT ck_assets_production_date CHECK (production_date IS NULL OR production_date >= DATE '1950-01-01');
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051551_AddFloorPlansAreasAndProductionDates') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261223051551_AddFloorPlansAreasAndProductionDates', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051600_DropYearMade') THEN
    UPDATE assets
    SET specs = COALESCE(specs, '[]'::jsonb)
                || jsonb_build_array(jsonb_build_object('Name', 'Year made', 'Value', year_made::text))
    WHERE year_made IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051600_DropYearMade') THEN
    UPDATE asset_change_items
    SET specs = COALESCE(specs, '[]'::jsonb)
                || jsonb_build_array(jsonb_build_object('Name', 'Year made', 'Value', year_made::text))
    WHERE year_made IS NOT NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051600_DropYearMade') THEN
    ALTER TABLE assets DROP CONSTRAINT ck_assets_year_made;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051600_DropYearMade') THEN
    ALTER TABLE assets DROP COLUMN year_made;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051600_DropYearMade') THEN
    ALTER TABLE asset_change_items DROP COLUMN year_made;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261223051600_DropYearMade') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261223051600_DropYearMade', '10.0.13');
    END IF;
END $EF$;
COMMIT;

START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261225141111_OnePrimaryBuildingPerStaff') THEN
    UPDATE staff_building_assignments s
    SET is_primary = false
    FROM buildings b
    WHERE b.id = s.building_id AND b.deleted_at IS NOT NULL AND s.is_primary;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261225141111_OnePrimaryBuildingPerStaff') THEN
    CREATE UNIQUE INDEX ix_staff_building_assignments_primary_staff ON staff_building_assignments (staff_id) WHERE is_primary;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM __ef_migrations_history WHERE "migration_id" = '20261225141111_OnePrimaryBuildingPerStaff') THEN
    INSERT INTO __ef_migrations_history (migration_id, product_version)
    VALUES ('20261225141111_OnePrimaryBuildingPerStaff', '10.0.13');
    END IF;
END $EF$;
COMMIT;

