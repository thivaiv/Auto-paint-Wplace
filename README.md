# Auto-paint Wplace (C# .NET 10 Precision Edition)

Phiên bản C# WinForms tối ưu cho Windows, giữ nguyên mã nguồn mở để dễ đọc, dễ sửa và tự build lại mà ko cần đóng gói hay obfuscate.

## 1. Tính năng nổi bật

1. **Phân biệt màu CIEDE2000 & Bảng 63 màu chuẩn Wplace (`ColorMath.cs`, `WplacePalette.cs`, `PalettePickerForm.cs`):**
   - Dùng chuẩn khoảng cách màu nhận thức **CIEDE2000** kết hợp khóa Voronoi 63 màu chuẩn Wplace để tự động né màu hàng xóm gần giống.
   - Hỗ trợ lấy tối đa 3 mẫu phụ (`Shift+F2`) và chọn màu né thủ công (`Alt+F2`).
   - Tự xử lý chuẩn xác màu trắng `#FFFFFF` trên nền bản đồ `#F8F4F0` và các tông nền sáng phổ biến để ko tô nhầm hoặc bỏ sót ô.
2. **Quét lưới vùng rộng & Subpixel Grid Lock (`GridAnalyzer.cs`, `GridLattice.cs`):**
   - Tự động đo kích thước ô `pitch` ở mức subpixel, khóa pha lưới để lọc nhiễu và bỏ qua chữ/viền bản đồ (`ShapeFilter`).
   - Phân biệt chuẩn xác chấm chưa tô vs ô đơn / mảng liền đã tô xong, hỗ trợ tốt từ zoom xa chấm 1×1 px đến zoom cận cảnh chấm lớn (~63% cỡ ô) hoặc mảng đặc khi tắt Dot Mode.
3. **Soi màu còn sót trong vùng (`ColorScanner.cs`, `ColorBreakdownForm.cs`):**
   - Chỉ cần 1 click nút **Soi màu** để quét toàn bộ 63 màu còn chấm chưa tô trong vùng đã khoanh, tự xếp hạng ds theo số ô cần tô giảm dần.
   - Bấm chọn bất kỳ màu nào trong ds là app tự nạp màu và quét lưới ngay lập tức.
4. **Chế độ Human, Live Verify & Quét bù (`ClickEngine.cs`):**
   - Tích hợp 4 mức preset **Human** (Cân bằng, Thong thả, Tự nhiên, Tay nhanh) vs chế độ **Classic Turbo**, sử dụng warm-up prefix, nhịp cụm (burst tempo), độ trễ nhảy dòng, micro-pause ngẫu nhiên và đường cong lia chuột Bezier.
   - Dùng timer 1 ms (`timeBeginPeriod(1)`), **Live Verify** kiểm tra 1 patch 3×3 + vòng 8 hướng ngay trước khi click để tránh tô đè hoặc tự dừng nếu lệch map.
   - Hỗ trợ tự động quét bù ô sót tối đa 3 lượt.
5. **An toàn & Tiện dụng (`MiniHudForm.cs`, `AppSettings.cs`):**
   - **Mouse-Hijack Failsafe**: Tự động dừng ngay nếu bạn giật chuột ra xa vị trí app vừa đặt (`> 65 px`).
   - **Mini HUD xuyên chuột**: Thanh trạng thái nhỏ gọn, tự né sang góc màn hình ko đè lên vùng vẽ khi ẩn cửa sổ chính, tự ẩn trước khi quét bù để ko lọt vào ảnh chụp.
   - Tự động lưu/khôi phục toàn bộ thông số người dùng vào `%LOCALAPPDATA%\WplacePainter\` (ko tạo file rác cạnh file `.exe`) và hỗ trợ `PerMonitorV2` đa màn hình.

## 2. Cấu trúc thư mục

- [WplacePainter.csproj](WplacePainter.csproj): Cấu hình project .NET 10 WinForms (`net10.0-windows`, `x64`, ko dùng thư viện ngoài).
- [Program.cs](Program.cs): Điểm khởi chạy app và chế độ chạy bộ kiểm thử `--selftest`.
- [Run.bat](Run.bat) & [scripts/Bootstrap.ps1](scripts/Bootstrap.ps1): Script tự kiểm tra môi trường, tự tải `.NET 10 SDK` + `Windows Desktop Runtime` (ko cần quyền Admin) nếu máy thiếu, rồi build bản Release và mở app chỉ với 1 click chuột.
- [Build-Exe.bat](Build-Exe.bat): Đóng gói 1 file `publish\WplacePainter.exe` chạy độc lập (Windows x64 self-contained, ko cần cài sẵn `.NET` trên máy nhận) để chia sẻ qua Google Drive / GitHub Releases.
- **Core/**:
  - [Core/AppSettings.cs](Core/AppSettings.cs): Lưu/khôi phục cấu hình người dùng gọn trong `%LOCALAPPDATA%\WplacePainter\settings.json`.
  - [Core/ClickEngine.cs](Core/ClickEngine.cs): Vòng lặp click đa luồng, `HumanRhythmController`, Bezier click, Live Verify, Mouse-Hijack Failsafe và tự quét bù.
  - [Core/ColorMath.cs](Core/ColorMath.cs): Bảng tra LUT sRGB/Lab, CIELAB `DeltaE` và công thức **CIEDE2000**.
  - [Core/ColorScanner.cs](Core/ColorScanner.cs): Bộ soi toàn bộ bảng 63 màu còn chấm chưa tô trong vùng quét.
  - [Core/GridAnalyzer.cs](Core/GridAnalyzer.cs): Thuật toán tách khối, ước lượng `pitch`, lọc dáng chấm, phân loại ô đã tô và chưa tô.
  - [Core/GridLattice.cs](Core/GridLattice.cs): Bộ khớp lưới subpixel 2D Gaussian khóa pha vùng rộng.
  - [Core/Models.cs](Core/Models.cs): Các kiểu dữ liệu cấu hình (`ScanOptions`, `ClickConfig`, `RhythmProfile`, `ScanResult`, ...).
  - [Core/PathOptimizer.cs](Core/PathOptimizer.cs): Sắp xếp lộ trình click (Zic-zac theo cụm, Zic-zac toàn hàng Serpentine, Gần nhất + 2-opt, và Nhánh liền kề tự nhiên Branch + Tô bù).
  - [Core/RegionGeometry.cs](Core/RegionGeometry.cs): Hỗ trợ chọn vùng Chữ nhật, Khoanh tự do (Lasso) và Đa giác (Polygon) lọc tâm sau khi tách khối giữ nguyên độ chuẩn lưới.
  - [Core/ScreenCapture.cs](Core/ScreenCapture.cs): Chụp màn hình và lấy màu pixel tốc độ cao qua Win32 `BitBlt`.
  - [Core/SelfTest.cs](Core/SelfTest.cs): Bộ 57 test tự động kiểm tra thuật toán và các ca thực tế.
  - [Core/Win32Native.cs](Core/Win32Native.cs): Các hàm Win32 P/Invoke (`SendInput`, `BitBlt`, `RegisterHotKey`, `DwmFlush`, `timeBeginPeriod`).
  - [Core/WplacePalette.cs](Core/WplacePalette.cs): Bảng 63 màu đặc chính thức của Wplace và bộ lọc Voronoi tự động né màu gần.
  - [Core/PaletteProfile.cs](Core/PaletteProfile.cs) & [Core/PaletteCalibrator.cs](Core/PaletteCalibrator.cs): Bộ học & lưu bảng 63 màu thực tế theo từng màn hình vào `%LOCALAPPDATA%\WplacePainter\palette_data.json` (tự nhận diện 1-click hoặc khoanh khung) để xử lý triệt để lệch màu Night Light / ICC / GPU giữa các máy khác nhau.
  - [Core/PaletteBarDetector.cs](Core/PaletteBarDetector.cs): Tự động tìm bảng 63 màu đang mở trên trình duyệt (hỗ trợ cả 2×32 chuẩn lẫn tự do khi menu xuống dòng 4×16, 3×22 hoặc lọc màu) và click chọn đúng màu trước khi chấm.
  - Tự động **Tự tô đa màu**: 1 click quét toàn bộ các màu còn sót trong vùng, tự pick từng màu trên menu và tô tuần tự theo nhịp Human + Live Verify + quét bù.
- **UI/**:
  - [UI/MainForm.cs](UI/MainForm.cs): Giao diện điều khiển chính gồm 3 bước (Chọn vùng/màu, Quét lưới, Điều khiển chấm).
  - [UI/ColorBreakdownForm.cs](UI/ColorBreakdownForm.cs): Cửa sổ xếp hạng các màu còn sót ô chưa tô trong vùng.
  - [UI/ColorPickerForm.cs](UI/ColorPickerForm.cs): Công cụ hút màu trực tiếp trên màn hình.
  - [UI/MiniHudForm.cs](UI/MiniHudForm.cs): Thanh trạng thái nổi xuyên chuột tự né vùng vẽ.
  - [UI/PalettePickerForm.cs](UI/PalettePickerForm.cs): Bảng chọn trực quan 63 màu Wplace.
  - [UI/PreviewForm.cs](UI/PreviewForm.cs): Cửa sổ xem trước đúng tỷ lệ 1:1 ds ô cần tô vs ô đã tô.
  - [UI/RegionSelectorForm.cs](UI/RegionSelectorForm.cs): Công cụ kéo chọn vùng vẽ trên màn hình.
  - [UI/Theme.cs](UI/Theme.cs): Bộ màu dark theme và helper tạo control thống nhất.

## 3. Cách chạy & Tự kiểm tra

- **Yêu cầu:** Windows 10/11 (x64). Ko cần cài sẵn thủ công — chỉ cần mở [Run.bat](Run.bat) là [scripts/Bootstrap.ps1](scripts/Bootstrap.ps1) sẽ tự check và tải về `.NET 10 SDK` + `Windows Desktop Runtime 10` (cài gọn vào `%LOCALAPPDATA%\Microsoft\dotnet`, ko cần quyền Admin, hỗ trợ fallback qua `winget`), đóng bản app cũ nếu đang mở, build Release rồi chạy luôn.
- **Tùy chọn nhanh qua [Run.bat](Run.bat):**
  - `Run.bat --check`: Chỉ kiểm tra môi trường `.NET 10` (tự tải nếu thiếu), chưa build.
  - `Run.bat --no-launch`: Tự kiểm tra/tải môi trường + build Release xong dừng, ko mở cửa sổ app.
  - `Run.bat --selftest`: Tự kiểm tra/tải môi trường + build Release + chạy bộ 57 test tự động (`SelfTest`).
- **Đóng gói 1 file `.exe` độc lập để gửi cho bạn bè (ko cần cài `.NET` trên máy nhận):**
  Mở [Build-Exe.bat](Build-Exe.bat) để xuất ra duy nhất 1 file tại `publish\WplacePainter.exe` (ko bị obfuscate, mang thẳng lên Google Drive hoặc gửi qua Zalo là chạy ngay).
- **Chạy thủ công nếu máy đã có [.NET 10 SDK](https://dotnet.microsoft.com/):**
  ```powershell
  dotnet run -c Release
  ```
- **Build ra file `.exe` thường (nằm ở `bin\Release\net10.0-windows\WplacePainter.exe`):**
  ```powershell
  dotnet build -c Release
  ```
- **Chạy bộ 57 test tự động (`SelfTest`):**
  ```powershell
  dotnet run -c Release -- --selftest
  ```

## 4. Phím tắt toàn cục

- **F2:** Hút màu chính tại vị trí con trỏ chuột.
- **Shift + F2:** Lấy thêm mẫu phụ (tối đa 3 mẫu khi màu bị đổi sắc trên nền đất/biển).
- **Alt + F2:** Thêm màu né thủ công tại vị trí con trỏ chuột.
- **F6:** Quét & đếm ô nhanh.
- **F7:** Bắt đầu chấm ngay sau khi quét xong.
- **F8 hoặc ESC:** Dừng khẩn cấp quá trình chấm bất cứ lúc nào.
