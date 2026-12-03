-- Chạy bằng sqlcmd (cần SQLCMD mode vì dùng biến $(DB_NAME)):
--   sqlcmd -C -S <host> -U sa -b -i data/user_management/seed.sql -v DB_NAME=UserManagement
-- Idempotent: chạy lại nhiều lần vẫn an toàn.
-- Chạy sau schema.sql. Bỏ qua nếu đã có dữ liệu.

USE [$(DB_NAME)];
GO

IF EXISTS (SELECT 1 FROM Users)
BEGIN
    PRINT N'Đã có dữ liệu, bỏ qua seed.';
    RETURN;
END

-- order_count khớp với số đơn của từng user trong data/order_management/seed.sql (5 đơn/user).
INSERT INTO Users (id, name, email, order_count) VALUES
('20000000-0000-0000-0000-000000000001', N'Nguyễn Văn An',   'an.nguyen@example.com', 5),
('20000000-0000-0000-0000-000000000002', N'Trần Thị Bình',   'binh.tran@example.com', 5),
('20000000-0000-0000-0000-000000000003', N'Lê Hoàng Cường',  'cuong.le@example.com', 5),
('20000000-0000-0000-0000-000000000004', N'Phạm Minh Đức',   'duc.pham@example.com', 5),
('20000000-0000-0000-0000-000000000005', N'Hoàng Thị Em',    'em.hoang@example.com', 5),
('20000000-0000-0000-0000-000000000006', N'Vũ Quang Huy',    'huy.vu@example.com', 5),
('20000000-0000-0000-0000-000000000007', N'Đặng Thu Hà',     'ha.dang@example.com', 5),
('20000000-0000-0000-0000-000000000008', N'Bùi Văn Khánh',   'khanh.bui@example.com', 5),
('20000000-0000-0000-0000-000000000009', N'Đỗ Thị Lan',      'lan.do@example.com', 5),
('20000000-0000-0000-0000-000000000010', N'Ngô Minh Long',   'long.ngo@example.com', 5);
GO
