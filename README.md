# The Crownless Warband

> **Thể loại:** AI-Driven Tactical Roguelite / Turn-based Auto Combat / Squad Strategy  
> **Nền tảng:** PC | **Engine:** Unity 2D (C#) | **Chế độ:** Single-player  
> **Tác giả:** Phạm Quốc Khánh — MSSV: 20225138 (Đại học Bách Khoa Hà Nội)

---

## Giới thiệu chung

**The Crownless Warband** là tựa game chiến thuật roguelite theo lượt, nơi người chơi đóng vai **Người chỉ huy đội hình (Squad Commander)** dẫn dắt biệt đội 5 anh hùng tiến qua các bản đồ phân nhánh để đối đầu với Boss **The Warden** và chinh phục **Endless Mode**.

Thay vì điều khiển thủ công từng đòn đánh, người chơi tập trung vào chiến lược vĩ mô:
- **Xây dựng đội hình & Vị trí 3×3:** Sắp xếp 5 tướng vào các hàng `Front`, `Mid`, `Back` (3 cột) để tận dụng quy tắc che chắn theo làn và kỹ năng bảo vệ đồng đội.
- **Thiết lập AI Policy & Chiến thuật:** Tùy chỉnh khuynh hướng hành vi (`Tấn Công`, `Phòng Thủ`, `Hỗ Trợ`, `Khống Chế`, `Cân Bằng`), mục tiêu ưu tiên và chế độ kích hoạt kỹ năng (`Auto` / `SemiAuto` / `Manual`).
- **Thích nghi & Phát triển qua từng Run:** Thu thập Di vật (Relics), Mảnh Chỉ Số, Vàng và nâng cấp Cây Kỹ Năng Meta bằng Crown Shards.

---

## Hệ thống Gameplay cốt lõi

### 1. Biệt đội 5 Nhân vật & Lưới chiến thuật 3×3
- **Arthur (Guardian):** Đỡ đòn hàng trước, tạo Giáp (`Bastion Shield`) và chắn đòn hộ đồng đội yếu (`Protect Ally`).
- **Roy (Vanguard):** Đấu sĩ cận chiến, gây Choáng (`Stunning Blow`) và quét hàng đầu kết hợp hút máu (`Crimson Cleave`).
- **Kalvin (Mage):** Pháp sư tầm xa, khống chế đơn mục tiêu (`Disable Frost`) và dội sát thương diện rộng (`Meteor Storm`).
- **Celine (Ranger):** Xạ thủ tầm xa (tỉ lệ chí mạng gốc 10%), Đánh Dấu mục tiêu (`Hunter's Mark`) và kết liễu (`Snipe Execute`).
- **Rumy (Medic):** Hỗ trợ hồi máu (`Emergency Heal`) và hồi máu kèm tạo lá chắn toàn đội (`Sanctuary Wave`).

### 2. Cơ chế Chiến đấu & Chỉ số
- **Lượt đấu 3 pha (`TurnManager`):** `Planning` → `AutoCombat` (theo thứ tự `Speed`) → `Resolution`.
- **Hệ thống chỉ số đầy đủ:** `HP`, `Tấn Công (ATK)`, `Phòng Thủ (DEF)`, `Tốc Độ (SPD)`, `Tỉ Lệ Chí Mạng` (gây **150%** sát thương; mặc định 1%, riêng Xạ Thủ 10%), `Hồi Máu & Lá Chắn (%)`, cùng `Giáp (Shield)` và `Năng Lượng (EN)`.
- **Quy tắc lưới 3×3:** Đòn cận chiến bị chặn bởi đồng minh đứng phía trước cùng cột; đòn tầm xa có thể bắn xuyên tuyến sau.

### 3. AI 2 Tầng Minh bạch (Explainable AI)
- **Tầng 1 — `SquadAI`:** Đánh giá toàn cục chiến trường và chuyển đổi chiến thuật đội (`Balanced`, `DirectAssault`, `BacklineDive`, `FocusFire`, `ProtectBackline`, `Defensive`) có cơ chế chống dao động (*Anti-Thrashing*).
- **Tầng 2 — `Utility AI` (`TargetEvaluator` & `ActionEvaluator`):** Chấm điểm mục tiêu và kỹ năng dựa trên đe dọa, khả năng kết liễu (kể cả kỳ vọng chí mạng), hiệu quả hồi/khiên, trạng thái (`Marked`, `Stunned`) và AI Policy.
- **Bảng Giải thích AI (`F3`):** Hiển thị trực tiếp chỉ số, điểm thành phần và lý do AI chọn mục tiêu/kỹ năng theo thời gian thực.

### 4. Tiến trình Roguelite & Meta Progression
- **Bản đồ Chiến dịch & Endless Mode:** Hành trình qua nhiều tầng với các node `Chiến đấu`, `Tinh Anh`, `Kho Báu`, `Cửa Hàng` và `Boss` (*The Warden* 3 giai đoạn). Có thể **Đầu hàng** ngay trên thanh Header bản đồ (kèm xác nhận 2 bước và tự động lưu).
- **18 Di vật 3 bậc (Bạc / Vàng / Kim Cương)** & **Mảnh Chỉ Số** nâng cấp sức mạnh suốt Run.
- **Cửa Hàng 2 kệ:**
  - *Kệ 1:* Di vật và Mảnh Chỉ Số theo cấp Shop (có thể *Đổi hàng*).
  - *Kệ 2 (Cố định):* *Thuốc Hồi Phục Chiến Đoàn*, *Chén Hồi Sinh Phượng Hoàng*, và *Mảnh Cường Hóa Chiến Đoàn* (+ATK, DEF & Max HP toàn đội, giá ×2 sau mỗi lần mua).
- **Cây Kỹ Năng Meta (16 Node):** Dùng `Crown Shards` tích lũy sau mỗi Run để nâng cấp vĩnh viễn cho toàn đội và từng Class (hỗ trợ Reset/Respec).
- **Save/Load đa Slot:** Lưu/tải tiến trình Run, đội hình và Meta dưới dạng JSON.

---

## Kiến trúc Kỹ thuật

Dự án áp dụng **Humble Object Pattern** tách biệt thành 3 assembly trong `Assets/_Project/Scripts/`:
1. **`CrownlessWarband.Core` (`Scripts/Core/`):** Logic thuần C# (`Battle`, `AI`, `Roguelite`, `Meta`, `Save`, `Events`) — không phụ thuộc `UnityEngine`, hỗ trợ giả lập hàng loạt (`AIBatchSimulator`) và kiểm thử deterministic.
2. **`CrownlessWarband.Data` (`Scripts/Data/`):** Các `ScriptableObject` định nghĩa dữ liệu tướng và kỹ năng.
3. **`CrownlessWarband.Presentation` (`Scripts/Presentation/`):** Giao diện `uGUI Canvas`, bản đồ Tilemap 2D, diễn hoạt nhân vật, VFX, âm thanh procedural và `F3` AI Debug Overlay.

---

## Cách chơi & Chạy game

### Chơi trực tiếp bằng tệp `.exe` (Khuyến nghị)
1. Tải và giải nén thư mục bản build Windows 64-bit của **The Crownless Warband** **trên mục release của repo này**.
2. Chạy trực tiếp tệp **`The_Crownless_Warband.exe`** để vào game ngay (không cần cài đặt Unity hay bất kỳ thư viện ngoài nào).

### Mở & Build từ mã nguồn (Tùy chọn)
1. Cài đặt **Unity Hub** và **Unity Editor `6000.3.21f1`** (xem chi tiết các gói phụ thuộc tại [requirements.txt](requirements.txt)).
2. Clone repository và mở thư mục dự án trong Unity Hub.
3. Mở scene `Assets/Scenes/SampleScene.unity`, nhấn **Play** để chạy thử hoặc chọn `File → Build Profiles → Windows (x86_64)` để xuất tệp `.exe`.

---

## Phím tắt nhanh
- `Space`: Bắt đầu / Tạm dừng / Tiếp tục diễn hoạt lượt đấu.
- `F3`: Bật / Tắt bảng phân tích AI giải thích được (*Explainable AI Debug*).
- `F8`: Mở cửa sổ Kiểm toán Chất lượng & Cân bằng tự động (*Headless QA Audit*).
- `Esc`: Đóng modal đang mở.
