# scTrans — Tài liệu yêu cầu phần mềm (SRS)

| Mục | Nội dung |
|---|---|
| Tên sản phẩm | scTrans — Screen Text Translator Overlay |
| Nền tảng | Windows 10 (1903+) / Windows 11, 64-bit |
| Phiên bản tài liệu | 0.1 (bản nháp) |
| Ngày | 2026-11-27 |

---

## 1. Mục tiêu

Người dùng chọn một (hoặc nhiều) vùng trên màn hình giống như Snipping Tool. Phần mềm ghi nhớ vùng đó, liên tục theo dõi nó; mỗi khi có text mới xuất hiện trong vùng, phần mềm tự nhận dạng chữ (OCR), phát hiện ngôn ngữ nguồn và dịch sang ngôn ngữ đích (mặc định: **tiếng Anh**), rồi hiển thị bản dịch dưới dạng overlay trên màn hình.

**Trường hợp sử dụng điển hình:** chơi game / xem video có phụ đề / đọc phần mềm hoặc chat bằng ngôn ngữ không biết (Nhật, Trung, Hàn, Nga…).

### 1.1. Ngoài phạm vi (phiên bản đầu)
- Dịch âm thanh / giọng nói.
- Dịch toàn bộ tài liệu, file PDF, ảnh tĩnh từ ổ đĩa.
- macOS / Linux / mobile.
- Ghi đè trực tiếp vào bộ nhớ hoặc can thiệp vào tiến trình của ứng dụng khác (chỉ làm việc qua ảnh chụp màn hình).

---

## 2. Thuật ngữ

| Thuật ngữ | Ý nghĩa |
|---|---|
| **Vùng theo dõi (Watch Region)** | Hình chữ nhật trên màn hình do người dùng chọn, được lưu lại và theo dõi liên tục. |
| **Overlay** | Cửa sổ trong suốt, luôn nằm trên cùng, dùng để hiển thị bản dịch. |
| **Chu kỳ quét** | Khoảng thời gian giữa hai lần chụp vùng theo dõi. |
| **OCR** | Nhận dạng ký tự quang học — chuyển ảnh thành text. |
| **Profile** | Bộ cấu hình đã lưu (các vùng + ngôn ngữ + kiểu hiển thị), ví dụ "Game A", "YouTube". |

---

## 3. Yêu cầu chức năng

Mức ưu tiên: **P0** = bắt buộc cho MVP, **P1** = nên có, **P2** = có thì tốt.

### 3.1. Chọn vùng màn hình (FR-SEL)

| ID | Yêu cầu | Ưu tiên |
|---|---|---|
| FR-SEL-01 | Khi nhấn phím tắt (mặc định `Ctrl+Shift+S`) hoặc nút trên tray/cửa sổ chính, màn hình bị làm mờ và người dùng kéo chuột để chọn một hình chữ nhật, giống Snipping Tool. | P0 |
| FR-SEL-02 | Trong khi kéo, hiển thị kích thước vùng (px) và viền nổi bật. `Esc` để huỷ, chuột phải để huỷ. | P0 |
| FR-SEL-03 | Hỗ trợ nhiều màn hình và các màn hình có tỉ lệ DPI khác nhau (per-monitor DPI aware v2); toạ độ lưu phải chính xác trên mọi màn hình. | P0 |
| FR-SEL-04 | Sau khi chọn, vùng được lưu lại (toạ độ tuyệt đối + màn hình chứa nó) và vẫn còn sau khi tắt/mở lại phần mềm. | P0 |
| FR-SEL-05 | Có thể hiển thị/ẩn viền của vùng theo dõi; có thể kéo/thay đổi kích thước vùng sau khi đã tạo. | P1 |
| FR-SEL-06 | Hỗ trợ nhiều vùng theo dõi cùng lúc, mỗi vùng có thể bật/tắt riêng. | P1 |
| FR-SEL-07 | Tuỳ chọn gắn vùng vào một cửa sổ (window-relative): khi cửa sổ ứng dụng đích di chuyển/đổi kích thước, vùng di chuyển theo. | P2 |
| FR-SEL-08 | Lưu nhiều vùng + cấu hình thành Profile; chuyển Profile nhanh. | P2 |

### 3.2. Theo dõi & phát hiện text mới (FR-MON)

| ID | Yêu cầu | Ưu tiên |
|---|---|---|
| FR-MON-01 | Khi chế độ theo dõi đang bật, phần mềm chụp vùng theo dõi theo chu kỳ (mặc định 500 ms, cấu hình được 100 ms – 5 s). | P0 |
| FR-MON-02 | Chỉ chạy OCR khi nội dung ảnh **thay đổi đáng kể** so với lần trước (so sánh perceptual hash / sai khác pixel vượt ngưỡng), để tiết kiệm CPU. | P0 |
| FR-MON-03 | Chống "nhấp nháy": chỉ dịch khi **text OCR** đã ổn định qua N lần liên tiếp (mặc định 2) — tránh dịch giữa chừng khi text đang hiện dần (hiệu ứng typewriter). Xét ổn định theo text chứ không theo ảnh, vì nền video/game luôn chuyển động. | P0 |
| FR-MON-04 | Nếu text OCR ra giống (hoặc gần giống, ví dụ độ tương đồng > 90%) text đã dịch trước đó thì không dịch lại, dùng kết quả cũ. | P0 |
| FR-MON-05 | Nếu vùng không chứa text (OCR rỗng hoặc độ tin cậy thấp) thì ẩn/giữ nguyên overlay theo cấu hình. | P0 |
| FR-MON-06 | Bật/tắt theo dõi bằng phím tắt (mặc định `Ctrl+Shift+T`) và từ tray icon. | P0 |
| FR-MON-07 | Chế độ "dịch một lần" (`Ctrl+Shift+D`): chụp vùng hiện tại và dịch ngay, không theo dõi liên tục. | P1 |
| FR-MON-08 | Tự tạm dừng khi màn hình khoá, máy ngủ, hoặc cửa sổ đích bị thu nhỏ (khi dùng FR-SEL-07). | P1 |
| FR-MON-09 | Ảnh chụp **không được chứa chính overlay của phần mềm** (dùng `SetWindowDisplayAffinity(WDA_EXCLUDEFROMCAPTURE)` hoặc tương đương), tránh vòng lặp dịch lại bản dịch. | P0 |

### 3.3. Nhận dạng chữ — OCR (FR-OCR)

| ID | Yêu cầu | Ưu tiên |
|---|---|---|
| FR-OCR-01 | Nhận dạng text trong ảnh vùng theo dõi, hỗ trợ tối thiểu: Anh, Việt, Nhật, Trung (giản thể + phồn thể), Hàn, Nga, Pháp, Đức, Tây Ban Nha. | P0 |
| FR-OCR-02 | Hỗ trợ text ngang; text dọc (tiếng Nhật/Trung) ở mức P1. | P0 / P1 |
| FR-OCR-03 | Tiền xử lý ảnh có thể cấu hình: phóng to (upscale), chuyển xám, tăng tương phản, đảo màu (chữ sáng trên nền tối), ngưỡng hoá. | P1 |
| FR-OCR-04 | Trả về text kèm vị trí (bounding box) từng dòng/khối để phục vụ chế độ overlay "đè lên chữ gốc". | P1 |
| FR-OCR-05 | Engine OCR có thể thay thế qua lớp trừu tượng (plugin): mặc định dùng Windows OCR (`Windows.Media.Ocr`, offline, miễn phí); tuỳ chọn Tesseract / PaddleOCR / OCR qua cloud. | P0 (interface) / P1 (thêm engine) |
| FR-OCR-06 | Gộp các dòng thành đoạn hợp lý trước khi dịch (không dịch từng dòng rời rạc làm mất ngữ cảnh). | P1 |

### 3.4. Phát hiện ngôn ngữ (FR-LID)

| ID | Yêu cầu | Ưu tiên |
|---|---|---|
| FR-LID-01 | Tự động phát hiện ngôn ngữ của text OCR được (mặc định: **Auto detect**). | P0 |
| FR-LID-02 | Cho phép người dùng cố định ngôn ngữ nguồn (bỏ qua auto detect) — tăng độ chính xác và giúp chọn đúng mô hình OCR. | P0 |
| FR-LID-03 | Kết hợp dấu hiệu từ hệ chữ viết (Unicode script: Kana → Nhật, Hangul → Hàn, Hán tự…) với thư viện phát hiện ngôn ngữ (ví dụ fastText lid.176, lingua) để xử lý tốt câu ngắn. | P1 |
| FR-LID-04 | Nếu ngôn ngữ phát hiện **trùng ngôn ngữ đích** thì không dịch (hiển thị nguyên văn hoặc ẩn, tuỳ cấu hình). | P0 |
| FR-LID-05 | Hiển thị ngôn ngữ đã phát hiện (mã + tên) trên overlay. | P1 |

### 3.5. Dịch (FR-TRN)

| ID | Yêu cầu | Ưu tiên |
|---|---|---|
| FR-TRN-01 | Dịch text sang ngôn ngữ đích, **mặc định tiếng Anh**; người dùng đổi được ngôn ngữ đích (ít nhất các ngôn ngữ ở FR-OCR-01). | P0 |
| FR-TRN-02 | Engine dịch có thể thay thế qua lớp trừu tượng. **Đã chốt cho MVP:** engine chính là **Google Dịch miễn phí** (endpoint `translate.googleapis.com`, `client=gtx`, không cần key); khi Google lỗi hoặc bị chặn thì tự chuyển sang **MyMemory** (API công khai miễn phí, không cần key, ~5.000 ký tự/ngày, tối đa 500 byte/lần). Người dùng chọn được: Google → MyMemory (mặc định) / chỉ Google / chỉ MyMemory. *(Ban đầu dự định dùng Bing qua endpoint của Edge, nhưng endpoint này đã ngừng hoạt động — HTTP 404, kiểm tra ngày 2026-11-27.)* Thêm sau: offline NLLB-200 / Opus-MT (P1); DeepL Free, Microsoft Translator F0, LLM (P2). | P0 (Google + Bing) / P1–P2 (thêm) |
| FR-TRN-03 | Người dùng nhập API key của mình cho các engine cần key; key được lưu mã hoá (Windows DPAPI / Credential Manager), không lưu plain text. | P2 |
| FR-TRN-04 | Cache bản dịch (key = text nguồn + cặp ngôn ngữ + engine) để không gọi lại API cho text đã dịch. | P0 |
| FR-TRN-05 | Có timeout và retry; khi engine lỗi, bị chặn tạm thời (HTTP 429) hoặc hết quota thì báo lỗi rõ ràng trên overlay và (tuỳ chọn) chuyển sang engine dự phòng. | P0 (báo lỗi) / P1 (dự phòng) |
| FR-TRN-06 | Với engine LLM: cho phép tuỳ chỉnh prompt/ngữ cảnh (ví dụ "đây là hội thoại trong game fantasy") và bảng thuật ngữ (glossary) cố định tên riêng. | P2 |
| FR-TRN-07 | Giới hạn tần suất gọi API (rate limit) có thể cấu hình. | P1 |

### 3.6. Hiển thị overlay (FR-OVL)

| ID | Yêu cầu | Ưu tiên |
|---|---|---|
| FR-OVL-01 | Hiển thị bản dịch trong cửa sổ overlay luôn-ở-trên (topmost), không chiếm focus của ứng dụng đang dùng. | P0 |
| FR-OVL-02 | Chế độ **click-through**: chuột/bàn phím đi xuyên qua overlay tới ứng dụng bên dưới (bật/tắt được). | P0 |
| FR-OVL-03 | Các chế độ hiển thị: (a) ngay dưới/trên vùng theo dõi; (b) cửa sổ nổi kéo thả tự do; (c) **thay thế cả vùng chọn**: overlay cùng vị trí/kích thước vùng, nền gần đặc che chữ gốc, bản dịch tự co cỡ chữ cho vừa; (d) **chỉ trong cửa sổ phần mềm**, không overlay; (e) chỉ che đúng từng dòng chữ gốc (dùng bounding box từ FR-OCR-04). | (a)(b)(c)(d) P0 — đã làm, (e) P1 |
| FR-OVL-04 | Tuỳ chỉnh: font, cỡ chữ, màu chữ, màu nền, độ trong suốt, viền/bóng chữ, độ rộng tối đa. | P0 (cơ bản) / P1 (đầy đủ) |
| FR-OVL-05 | Tuỳ chọn hiển thị song song text gốc + bản dịch. | P1 |
| FR-OVL-06 | Tự ẩn overlay sau X giây không có text mới (cấu hình được, mặc định: không tự ẩn). | P1 |
| FR-OVL-07 | Phím tắt ẩn/hiện nhanh overlay (mặc định `Ctrl+Shift+H`). | P0 |
| FR-OVL-08 | Hiển thị trạng thái nhỏ: đang xử lý / lỗi / tạm dừng. | P1 |

### 3.7. Lịch sử & tiện ích (FR-HIS)

| ID | Yêu cầu | Ưu tiên |
|---|---|---|
| FR-HIS-01 | Lưu lịch sử các cặp (text gốc, bản dịch, ngôn ngữ, thời gian) trong phiên; xem lại trong cửa sổ chính. | P1 |
| FR-HIS-02 | Copy text gốc / bản dịch vào clipboard bằng một click hoặc phím tắt. | P1 |
| FR-HIS-03 | Xuất lịch sử ra file (TXT/CSV). | P2 |
| FR-HIS-04 | Đọc bản dịch thành tiếng (TTS). | P2 |
| FR-HIS-05 | Cho phép sửa text OCR sai rồi dịch lại thủ công. | P2 |

### 3.8. Ứng dụng & cấu hình (FR-APP)

| ID | Yêu cầu | Ưu tiên |
|---|---|---|
| FR-APP-01 | Chạy nền với icon ở system tray; menu tray gồm: Chọn vùng, Bật/Tắt theo dõi, Dịch một lần, Cài đặt, Thoát. | P0 |
| FR-APP-02 | Cửa sổ Cài đặt: ngôn ngữ nguồn/đích, engine OCR/dịch, API key, chu kỳ quét, phím tắt, giao diện overlay. | P0 |
| FR-APP-03 | Mọi phím tắt đều đổi được; phát hiện và báo khi phím tắt bị trùng với ứng dụng khác. | P1 |
| FR-APP-04 | Lưu cấu hình vào file (ví dụ `%APPDATA%\scTrans\config.json`). | P0 |
| FR-APP-05 | Tuỳ chọn khởi động cùng Windows. | P2 |
| FR-APP-06 | Giao diện ứng dụng hỗ trợ tiếng Việt và tiếng Anh. | P2 |

---

## 4. Luồng xử lý chính

```
[Người dùng chọn vùng] ──► lưu Watch Region
          │
          ▼
┌──────── Vòng lặp theo dõi (mỗi chu kỳ quét) ────────┐
│ 1. Chụp vùng (loại trừ overlay của chính mình)     │
│ 2. So sánh với ảnh trước ── không đổi ──► bỏ qua   │
│ 3. Chờ ảnh ổn định N lần                           │
│ 4. Tiền xử lý ảnh → OCR → text + bounding box      │
│ 5. Text rỗng / trùng text cũ ──► bỏ qua            │
│ 6. Phát hiện ngôn ngữ                              │
│    └─ trùng ngôn ngữ đích ──► không dịch           │
│ 7. Tra cache ── có ──► dùng lại                    │
│ 8. Gọi engine dịch → lưu cache                     │
│ 9. Cập nhật overlay + lịch sử                      │
└────────────────────────────────────────────────────┘
```

Bước 4–8 chạy trên luồng nền; luồng UI không bao giờ bị chặn. Nếu một lần xử lý chưa xong mà ảnh đã đổi tiếp, chỉ giữ lại yêu cầu mới nhất (huỷ/bỏ qua yêu cầu cũ).

---

## 5. Yêu cầu phi chức năng

| ID | Hạng mục | Yêu cầu |
|---|---|---|
| NFR-01 | Độ trễ | Từ lúc text ổn định trên màn hình tới lúc hiển thị bản dịch: ≤ 1,5 s với engine online (mạng bình thường), ≤ 3 s với engine offline trên CPU tầm trung. OCR riêng: ≤ 300 ms cho vùng 800×200 px. |
| NFR-02 | Tài nguyên | Khi màn hình không đổi: CPU ≤ 2%. Khi đang dịch liên tục: CPU trung bình ≤ 15% (CPU 4 nhân hiện đại). RAM ≤ 300 MB (không tính mô hình offline). |
| NFR-03 | Ảnh hưởng tới ứng dụng khác | Không làm giảm FPS của game đáng kể (mục tiêu ≤ 5%). Không chèn DLL / hook vào tiến trình khác. |
| NFR-04 | Độ chính xác | OCR đúng ≥ 95% ký tự với text rõ, nền đơn giản, cỡ chữ ≥ 14 px. Phát hiện ngôn ngữ đúng ≥ 95% với câu ≥ 10 ký tự. |
| NFR-05 | Tương thích | Windows 10 1903+ / Windows 11; nhiều màn hình; DPI 100%–250%; hoạt động với game ở chế độ **windowed / borderless**. |
| NFR-06 | Quyền riêng tư | Ảnh chụp chỉ xử lý trong RAM, không lưu ra đĩa (trừ khi bật chế độ debug). Chỉ text (không phải ảnh) được gửi tới engine dịch online. Hiển thị rõ engine nào gửi dữ liệu ra Internet. Có chế độ **hoàn toàn offline**. |
| NFR-07 | Bảo mật | API key mã hoá bằng DPAPI; không ghi key vào log. |
| NFR-08 | Ổn định | Chạy liên tục ≥ 8 giờ không rò rỉ bộ nhớ, không crash. Lỗi mạng/engine không làm dừng vòng lặp theo dõi. |
| NFR-09 | Khả năng mở rộng | OCR, phát hiện ngôn ngữ, dịch đều đi qua interface để thêm engine mới không phải sửa phần lõi. |
| NFR-10 | Cài đặt | Dùng cá nhân: bản portable (giải nén là chạy), không cần installer hay ký số (code signing); không cần quyền admin để chạy. |
| NFR-11 | Log | Ghi log có cấp độ (error/warn/info/debug) vào `%APPDATA%\scTrans\logs`, xoay vòng file. |

---

## 6. Ràng buộc & rủi ro đã biết

| # | Vấn đề | Hướng xử lý |
|---|---|---|
| R1 | Game chạy **fullscreen exclusive** (DirectX) thường không cho cửa sổ khác vẽ lên trên. | Ghi rõ trong tài liệu: khuyên dùng chế độ borderless/windowed. Overlay trong game (hook DirectX) nằm ngoài phạm vi. |
| R2 | Nội dung có **DRM** (Netflix, một số trình phát) bị chụp ra màn hình đen. | Phát hiện ảnh toàn đen và báo cho người dùng; không tìm cách vượt DRM. |
| R3 | Overlay đè lên vùng theo dõi có thể bị chính phần mềm chụp lại. | FR-MON-09 (loại trừ khỏi capture); dự phòng: ẩn overlay trong tích tắc chụp. |
| R4 | Text có hiệu ứng (chữ chạy, chữ nhấp nháy, nền động) gây OCR sai hoặc dịch liên tục. | Ngưỡng ổn định (FR-MON-03), so sánh độ tương đồng text (FR-MON-04), tiền xử lý ảnh. |
| R5 | Chi phí & quota API dịch online. | Cache, rate limit, chỉ dịch khi text đổi, hỗ trợ engine offline. |
| R6 | Windows OCR cần gói ngôn ngữ OCR tương ứng được cài trong Windows, và **không hỗ trợ đọc tiếng Việt**. | Kiểm tra khi khởi động; hướng dẫn cài gói ngôn ngữ (`Add-WindowsCapability`). Đọc tiếng Việt cần engine OCR khác (Tesseract/PaddleOCR, P1). |
| R7 | Điều khoản sử dụng của game (anti-cheat). | Chỉ dùng chụp màn hình chuẩn của Windows, không đọc bộ nhớ tiến trình → hạn chế bị anti-cheat đánh dấu. |
| R8 | Google Dịch miễn phí là endpoint **không chính thức**: có thể bị giới hạn tần suất (HTTP 429) hoặc thay đổi bất cứ lúc nào. | Cache (FR-TRN-04), chỉ dịch khi text đổi (FR-MON-02/04), rate limit (FR-TRN-07), engine dự phòng miễn phí (FR-TRN-02/05). Chấp nhận được vì chỉ dùng cá nhân. |
| R9 | Phụ đề video đổi nhanh (1–3 s/câu), game có hội thoại chạy chữ dần. | Chu kỳ quét mặc định 300–500 ms, ngưỡng ổn định 2 lần chụp; ưu tiên tốc độ hơn độ chính xác tuyệt đối. |

---

## 7. Gợi ý công nghệ (không bắt buộc)

| Thành phần | Lựa chọn gợi ý |
|---|---|
| Ngôn ngữ / UI | C# + .NET 8 (WPF/WinUI 3) — truy cập Windows OCR & Graphics Capture API thuận tiện nhất. Phương án khác: Python + PySide6 (nhanh làm prototype, dễ tích hợp PaddleOCR/Argos). |
| Chụp màn hình | Windows.Graphics.Capture hoặc DXGI Desktop Duplication (nhanh, ít CPU); fallback GDI `BitBlt`. |
| OCR | `Windows.Media.Ocr` (mặc định) · Tesseract · PaddleOCR / RapidOCR (ONNX). |
| Phát hiện ngôn ngữ | Unicode script heuristic + fastText `lid.176` hoặc lingua. |
| Dịch | DeepL / Google / Microsoft Translator API · LLM API · Argos Translate / NLLB (offline). |
| Lưu cấu hình | JSON; API key qua DPAPI / Windows Credential Manager. |

---

## 8. Kế hoạch phát hành theo giai đoạn

**MVP (v0.1)** — toàn bộ yêu cầu P0:
1 vùng theo dõi, chọn vùng kiểu Snipping Tool, Windows OCR, auto detect ngôn ngữ, Google Dịch miễn phí (không cần key), mặc định dịch sang tiếng Anh, overlay dưới vùng / cửa sổ nổi, click-through, tray icon, phím tắt, cache, cấu hình cơ bản.

**v0.2** — P1:
Nhiều vùng, overlay đè lên chữ gốc, tiền xử lý ảnh, thêm engine OCR/dịch (gồm offline), lịch sử, text dọc, fallback engine.

**v1.0** — P2 + hoàn thiện:
Profile, gắn vùng theo cửa sổ, engine cần key (DeepL/LLM + glossary/prompt), TTS, xuất lịch sử, khởi động cùng Windows, giao diện đa ngôn ngữ.

---

## 9. Tiêu chí nghiệm thu MVP

1. Nhấn `Ctrl+Shift+S`, kéo chọn một vùng trên màn hình phụ có DPI 150% → vùng được lưu đúng vị trí; khởi động lại app vẫn còn.
2. Mở một đoạn text tiếng Nhật trong vùng → trong ≤ 1,5 s overlay hiện bản dịch tiếng Anh, nhãn ngôn ngữ "ja".
3. Đổi text trong vùng sang tiếng Hàn → overlay tự cập nhật bản dịch mới, không cần thao tác.
4. Để text tiếng Anh trong vùng → không gọi API dịch (kiểm tra qua log).
5. Màn hình đứng yên 1 phút → không có lời gọi OCR/dịch nào; CPU ≤ 2%.
6. Overlay đặt đè lên vùng theo dõi → không bị dịch lại chính bản dịch.
7. Bật click-through → click qua overlay vẫn tương tác được với ứng dụng bên dưới.
8. Rút mạng → overlay báo lỗi rõ ràng, app không crash; cắm lại mạng → tự hoạt động lại.
9. Đổi ngôn ngữ đích sang tiếng Việt trong Cài đặt → các bản dịch tiếp theo ra tiếng Việt.

---

## 10. Quyết định đã chốt (2026-11-27)

| # | Câu hỏi | Quyết định |
|---|---|---|
| 1 | Engine dịch cho MVP | **Google Dịch miễn phí** làm chính, tự chuyển sang **MyMemory miễn phí** khi lỗi; cả hai không cần key. Offline (NLLB/Opus-MT) ở P1; DeepL/Microsoft F0/LLM ở P2. |
| 2 | Bắt buộc offline? | **Không.** Dùng dịch online là chính; offline (Argos) chỉ là dự phòng P1. |
| 3 | Mục đích chính | **Game và video** (phụ đề, hội thoại) → tối ưu tốc độ phản hồi, overlay click-through, chu kỳ quét ngắn. |
| 4 | Game fullscreen exclusive | **Không hỗ trợ.** Dùng game ở chế độ Borderless / Windowed (xem R1). |
| 5 | Phân phối | **Cá nhân.** Bản portable, không cần installer, ký số hay xét giấy phép phân phối. |
