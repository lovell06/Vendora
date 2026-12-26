# Vendora: Brand Guidelines

> Nguồn: `src/Web/wwwroot/app.css`, `src/Web/Components/Theming/VendoraTheme.cs`, `src/Web/Components/UI/Shapes/`. Cập nhật 2026-12-26 theo bộ giao diện đã duyệt.

## 1. Tính cách

- **Cảm giác:** hiện đại, tươi, dễ mua. Cửa hàng dùng mảng màu lớn và hình khối của Material 3 Expressive; trang quản trị yên tĩnh hơn để làm việc.
- **Nguyên tắc:** sản phẩm luôn là thứ nổi bật nhất; mỗi màn hình một việc chính; phân cấp bằng cỡ chữ và mảng màu, không bằng viền; thao tác phá huỷ luôn có đường lui; không hiện tính năng chưa có API.

## 2. Màu sắc

**Màu thương hiệu**, lấy từ logo, giống nhau ở nền sáng và nền tối. Dùng cho mảng lớn: khối đầu trang, đầu danh mục, hình sau sản phẩm.

| Màu | Nền | Chữ trên nền đó | Lớp CSS |
| --- | --- | --- | --- |
| Xanh | `#2563EB` | `#FFFFFF` | `field-blue`, `tone-blue` |
| Cam | `#FF6A3D` | `#3B0A00` | `field-orange`, `tone-orange` |
| Vàng | `#FFC65C` | `#271900` | `field-yellow`, `tone-yellow` |
| Xanh đêm | `#0F1F4B` | `#FFFFFF` | `field-navy`, `tone-navy` |
| Xanh nhạt | `#B4C5FF` | `#00174B` | `field-sky`, `tone-sky` |
| Cam nhạt | `#FFB59F` | `#3B0A00` | `field-peach`, `tone-peach` |

**Màu theo vai trò**, đổi theo giao diện sáng và tối:

| Vai trò | Sáng | Tối | Dùng cho |
| --- | --- | --- | --- |
| Primary | `#2563EB` | `#B4C5FF` | Nút chính, liên kết, mục đang chọn |
| On primary | `#FFFFFF` | `#002A78` | Chữ trên primary |
| Primary container | `#DBE1FF` | `#003EA8` | Nút phụ, mục đang chọn ở thanh dưới |
| Surface | `#FFFFFF` | `#121318` | Nền trang |
| Surface container low | `#F7F6FB` | `#1A1B21` | Thẻ sản phẩm, menu quản trị |
| Surface container | `#F1F0F7` | `#1E1F25` | Ô tìm kiếm, chip chưa chọn |
| Surface overlay | `#FFFFFF` | `#292A2F` | Menu, hộp thoại |
| On surface | `#1A1B21` | `#E3E2E9` | Chữ chính |
| On surface variant | `#46464C` | `#C6C6CD` | Chữ phụ |
| Outline | `#76767D` | `#909097` | Viền ô nhập |
| Outline variant | `#DAD9E0` | `#46464C` | Đường kẻ mảnh |
| Success / container | `#1E6B3A` / `#C9F0D3` | `#8DD9A4` / `#1B4D2B` | "Đang bán", "Còn hàng" |
| Warning / container | `#7A5300` / `#FFDEA9` | `#F3C46B` / `#5E4100` | "Sắp hết", phiên sắp hết hạn |
| Error / container | `#B3261E` / `#F9DEDC` | `#FFB4AB` / `#8C1D18` | Lỗi, nút nguy hiểm |

**Quy tắc:**

- Không viết mã màu trong `.razor` hay `.razor.css`; chỉ dùng biến trong `app.css`. Khi đổi màu, sửa cả `VendoraTheme.cs`.
- Nút chính luôn là xanh. Cam và vàng là màu của mảng lớn, không phải màu của nút hay của trạng thái.
- Mỗi danh mục có một hình và một màu riêng (`CategoryStyle`), giống nhau ở mọi trang.
- Mọi cặp chữ và nền trong bảng đạt WCAG AA (4,5:1); số đo nằm ở [hướng dẫn UI](../Components/UI/README.md#contrast-wcag-aa-needs-451).

## 3. Chữ

Font: **Roboto Flex** (`wwwroot/fonts/roboto-flex`, giấy phép OFL), không thêm font thứ hai. Tiêu đề rộng và đậm (`font-stretch` 122%, độ đậm 760); chữ thường để mặc định.

| Biến | Cỡ | Dùng cho |
| --- | --- | --- |
| `--type-display` | 38 tới 80px | Dòng chữ lớn nhất của trang |
| `--type-display-small` | 32 tới 56px | Tên danh mục, kết quả tìm kiếm |
| `--type-headline`, `--type-admin-title` | 28 tới 40px | Tiêu đề phần, tiêu đề trang quản trị |
| `--type-title-large` | 22 tới 28px | Tiêu đề hộp thoại, giá ở khối lớn |
| `--type-title` | 20px | Tiêu đề thẻ |
| `--type-body` | 16px | Văn bản |
| `--type-table`, `--type-label` | 15px | Ô bảng, nhãn, nút |
| `--type-supporting` | 14px | Ghi chú |
| `--type-caption` | 13px | Chữ nhỏ nhất |

Số (giá, mã, số lượng) dùng `tabular-nums`, cột số căn phải. Nút không in hoa.

## 4. Hình khối, khoảng cách, chuyển động

- **Hình khối:** mười hình trong `shapes.js` (tròn, bánh quy, mặt trời, cỏ bốn lá, lục giác...). Hình nằm sau ảnh sản phẩm, không đặt chữ lên hình. Ảnh còn nền thì nằm trong khung bo góc; ảnh nền trong suốt thì nhô ra khỏi hình (`ShapePhoto`, tham số `Cutout`).
- **Bo góc:** 8, 12, 20, 28, 36px; nút bo tròn hết, cao 48px.
- **Khoảng cách:** `--space-1…8` = 4, 8, 12, 16, 24, 32, 48, 64px.
- **Bóng:** chỉ cho lớp nổi (menu, hộp thoại, thông báo). Thẻ phân biệt bằng nền, không có viền hay bóng.
- **Bố cục:** nội dung tối đa 1320px; đầu trang 76px (64px trên điện thoại). Dưới 840px cửa hàng có thanh điều hướng ở dưới, menu quản trị thành khung trượt.
- **Mở và đóng đối xứng:** mở bằng cách nào thì đóng ngược lại đúng cách đó, không biến mất đột ngột.
- **Màu động:** chỉ ở mảng lớn, nút có nền và chip đang chọn. Biểu mẫu và bảng đứng yên. Người dùng tắt được trong menu tài khoản; `prefers-reduced-motion` tắt mọi chuyển động.
- **Biểu tượng:** Material Symbols Rounded (giấy phép Apache 2.0), lấy từ `AppIcons`.

## 5. Giọng văn

- **Ngôn ngữ:** giao diện mặc định là tiếng Anh, có tuỳ chọn tiếng Việt (trong menu tài khoản). Viết chuỗi bằng tiếng Anh trong code và thêm bản dịch vào `src/Web/Localization/SharedResource.vi.resx`.
- **Câu chữ:** câu ngắn, động từ đầu câu ("Add category" / "Thêm danh mục", "Save changes" / "Lưu thay đổi"). Thông báo thành công nói điều đã xảy ra ("Deleted category T-shirts" / "Đã xoá danh mục Áo thun").
- **Lỗi:** nói chuyện gì xảy ra và làm gì tiếp ("This SKU already exists. Change it and try again."). Không hiện stack trace hay JSON thô.

## 6. Logo và tài sản

**Ý tưởng:** chính tên Vendora là logo. Chữ V là hai dải màu bắt chéo, chữ o là một bông hoa sáu cánh, cùng họ với các hình màu của giao diện. Các chữ còn lại dựng từ Roboto Flex đậm và rộng (giấy phép OFL), đã chuyển thành nét vẽ.

| Phần | Màu |
| --- | --- |
| Dải trái của chữ V | `#4DB5FF` → `#2563EB` → `#1A2FA8` |
| Dải phải của chữ V | `#FFA04D` → `#FB4560` → `#A8155F` |
| Bông hoa | `#FFC247` → `#FF7A3D` → `#F0327A` |
| Chữ | `#0F1F4B` trên nền sáng, `#F5F7FC` trên nền tối (`--brand-ink`) |

**Trong Web:** `BrandLink.razor` vẽ logo bằng SVG ngay trong trang, nên màu chữ đổi theo theme và logo chuyển động khi rê chuột.

**File trong `wwwroot`:**

- `vendora-light.svg`, `vendora-dark.svg` (nền trong suốt): dùng khi cần file rời, ví dụ tài liệu.
- Email không hiện được SVG, nên thư xác minh gửi kèm ảnh `src/Services/Identity/Worker/Emails/header.jpg`.
- Trang tài liệu API dùng `src/ApiGateway/wwwroot/favicon.svg` (chỉ chữ V).
- `favicon.png` (256×256), `favicon-vendora-light/dark.png` (64×64), `favicon.ico` (16, 32, 48, 64): chỉ có chữ V.

**Quy tắc dùng:**

- Vùng trống quanh logo tối thiểu bằng chiều cao chữ "e".
- Logo đầy đủ rộng tối thiểu 100px; nhỏ hơn thì chỉ dùng chữ V.
- Không đặt bản nhiều màu lên mảng xanh, cam hoặc vàng; chỗ đó cần một bản một màu.
- Không đổi màu từng phần, kéo méo, xoay, thêm bóng hay đặt bản nền sáng lên nền tối.
