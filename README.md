# scTrans — dịch chữ trên màn hình bằng overlay

Chọn một vùng màn hình (giống Snipping Tool); mỗi khi chữ trong vùng thay đổi, scTrans tự đọc chữ (Windows OCR),
nhận ngôn ngữ và dịch (mặc định sang tiếng Anh), rồi hiện bản dịch ngay dưới vùng đó. Dành cho game và video.

Yêu cầu chi tiết: [docs/requirements.md](docs/requirements.md).

## Chạy

Cần Windows 10 2004+ / Windows 11 và .NET 10 SDK.

```powershell
dotnet run --project src/ScTrans
```

Bản portable (một thư mục, không cần cài .NET trên máy chạy):

```powershell
dotnet publish src/ScTrans -c Release -r win-x64 --self-contained -o publish
```

Thêm `--debug` khi chạy `scTrans.exe` để log ghi cả text OCR và bản dịch.

## Sử dụng

Cửa sổ chính có: chọn vùng / hiện lại vùng, chọn ngôn ngữ nguồn → đích và engine, nút bắt đầu/dừng theo dõi,
dịch một lần, ẩn/hiện overlay, bản dịch gần nhất và lịch sử trong phiên (chuột phải để copy).
Đóng cửa sổ chỉ ẩn nó xuống khay hệ thống, app vẫn tiếp tục dịch; muốn tắt hẳn bấm **Thoát**.
Chạy với `--minimized` (hoặc bật trong Cài đặt) để mở app mà không hiện cửa sổ chính.

**Hiển thị bản dịch** (chọn ở cửa sổ chính, menu khay hoặc Cài đặt):

| Chế độ | Kết quả |
|---|---|
| Thay thế chữ trong vùng chọn | Overlay đúng vị trí và kích thước vùng chọn, che chữ gốc bằng bản dịch; cỡ chữ tự co cho vừa khung. Khi chữ gốc đã ở ngôn ngữ đích thì không che. |
| Overlay bên dưới vùng chọn | Bản dịch nằm ngay dưới vùng (hoặc trên nếu hết chỗ), vẫn thấy chữ gốc. Mặc định. |
| Overlay tự do | Như trên nhưng ở vị trí bạn kéo thả. |
| Chỉ trong cửa sổ scTrans | Không có overlay; bản dịch chỉ hiện trong cửa sổ chính. |

Overlay không xuất hiện trong ảnh chụp màn hình nên scTrans vẫn đọc được chữ gốc bên dưới. Khi chạy `--debug`,
ảnh overlay mới nhất được lưu ở `%APPDATA%\scTrans\logs\overlay-last.png`.

| Phím tắt mặc định | Việc |
|---|---|
| `Ctrl+Shift+S` | Chọn vùng cần dịch (Esc / chuột phải để huỷ) |
| `Ctrl+Shift+T` | Bật / tắt theo dõi |
| `Ctrl+Shift+D` | Dịch một lần ngay bây giờ |
| `Ctrl+Shift+H` | Ẩn / hiện overlay |

- Nháy đúp icon **文** ở khay hệ thống để mở cửa sổ chính; chuột phải để đổi ngôn ngữ đích, cài đặt, mở log, thoát.
- Muốn kéo overlay đi chỗ khác: bỏ "Click xuyên qua overlay" trong menu khay, kéo overlay, rồi bật lại.
- Game phải chạy ở chế độ **Borderless** hoặc **Windowed** (overlay không hiện được trên fullscreen exclusive).

## Engine

- **OCR:** Windows.Media.Ocr (offline). Chỉ đọc được ngôn ngữ đã cài gói OCR trong Windows; Windows OCR không hỗ trợ tiếng Việt.
  Cài thêm (PowerShell chạy Admin), ví dụ tiếng Hàn:

  ```powershell
  Add-WindowsCapability -Online -Name "Language.OCR~~~ko-KR~0.0.1.0"
  ```

- **Dịch:** Google Dịch miễn phí (không cần key) → tự chuyển sang MyMemory khi Google lỗi hoặc bị giới hạn.
  Cả hai đều là dịch vụ online: chỉ text (không phải ảnh) được gửi đi.

## Dữ liệu

- Cấu hình: `%APPDATA%\scTrans\config.json`
- Log (giữ 7 ngày): `%APPDATA%\scTrans\logs`
- Đặt biến môi trường `SCTRANS_DATA_DIR` để dùng thư mục khác (test tự dùng thư mục tạm, không đụng dữ liệu thật).

## Test

```powershell
dotnet test
```

Gồm cả test gọi Google/MyMemory thật qua mạng (`Category=Network`); bỏ qua chúng bằng `--filter Category!=Network`.

## Cấu trúc

```
src/ScTrans/
  Core/          cấu hình, chụp màn hình, phát hiện thay đổi, OCR, phát hiện ngôn ngữ, pipeline
  Translation/   Google, MyMemory, fallback, cache
  UI/            chọn vùng, overlay, khay hệ thống, cài đặt
  Native/        Win32 interop, phím tắt toàn cục
tests/ScTrans.Tests/
```
