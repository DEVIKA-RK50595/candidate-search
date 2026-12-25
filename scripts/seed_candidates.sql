-- Bulk seed script for Task 13 scalability testing
-- Adjust generate_series(1, 100000) to 1000000 or 10000000 as hardware permits.

WITH bench_tenant AS (
    INSERT INTO tenants ("Id", "Name", "Slug", "CreatedAt")
    VALUES (gen_random_uuid(), 'Benchmark Tenant', 'bench-tenant', NOW())
    ON CONFLICT ("Slug") DO UPDATE SET "Name" = EXCLUDED."Name"
    RETURNING "Id"
),
sample_hash AS (
    SELECT "PasswordHash" FROM candidates LIMIT 1
)
INSERT INTO candidates (
    "TenantId",
    "Email",
    "PasswordHash",
    "FullName",
    "DateOfBirth",
    "Gender",
    "Location",
    "Education",
    "CreatedAt",
    "LastLoginAt"
)
SELECT
    bt."Id",
    'bench_' || gs || '@example.com',
    sh."PasswordHash",
    'Bench Candidate ' || gs,
    DATE '1990-01-01' + ((gs % 9000))::int,
    (ARRAY['Female', 'Male', 'Other'])[1 + (gs % 3)],
    (ARRAY['Kerala', 'Kochi', 'Bengaluru', 'Chennai', 'Hyderabad'])[1 + (gs % 5)],
    (ARRAY['B.Tech', 'M.Tech', 'MBA', 'MCA', 'PhD'])[1 + (gs % 5)],
    NOW() - ((gs % 365) || ' days')::interval,
    CASE WHEN gs % 5 = 0 THEN NULL ELSE NOW() - ((gs % 90) || ' days')::interval END
FROM generate_series(1, 100000) AS gs
CROSS JOIN bench_tenant bt
CROSS JOIN sample_hash sh
ON CONFLICT DO NOTHING;