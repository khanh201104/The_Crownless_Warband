# Báo Cáo Đánh Giá Playtest Độc Lập — *The Crownless Warband*

- **Ngày kiểm thử:** 2026-12-08
- **Phiên bản hiển thị:** v2.1 (`SampleScene` — Unity `6000.3.21f1`)
- **Góc nhìn đánh giá:** Người chơi Tactical Roguelite / Turn-based Squad RPG kỳ cựu (*Darkest Dungeon, Slay the Spire, Into the Breach, Unicorn Overlord*) kiêm QA Game Tester độc lập
- **Phương pháp:** Vào Play Mode trực tiếp bằng Unity CLI, tương tác qua uGUI thực tế, chụp & kiểm duyệt trực tiếp 46 ảnh Game View (`Screenshots/playtest_01_*.png` -> `playtest_46_*.png`), không sửa đổi bất kỳ file nào trong `Assets/`.

---

## 1. Tóm tắt hành trình Playtest

Đã hoàn thành trải nghiệm đầy đủ cả **7 chặng** xuyên suốt **2 Run thực chiến liên tiếp** với đội hình mặc định 5 tướng (**Arthur** Trước 1, **Roy** Trước 2, **Kalvin** Giữa 2, **Celine** Sau 1, **Rumy** Sau 3):

### Run 1 — 0% Meta (`0/80 Kỹ năng`, `0 Crown Shards`)
1. **Tầng 1 — Chiến Đấu (`Thành Đổ Nát`):** Thắng gọn sau ~3 lượt. Đã thử chuyển chế độ kỹ năng `AUTO -> SEMI -> MAN` cho `Disable Frost` của Kalvin. Nhận Di vật Rủi ro **`Cursed Crown`** (`+15% HP địch`, `+50% Crown Shards`, `+15 Energy` đầu trận).
2. **Tầng 2 — Chợ Đen:** Mua **`Chain Relay`** trả giá bằng **`-18% HP toàn đội`**.
3. **Tầng 3 — Tinh Anh (`Khu Công Nghiệp`):** Đối đầu 4 quái Tinh Anh (`[Armored] Ogre Bastion`, `[Berserker] Orc Raider`, `[Armored] Goblin Crossbow`, `[Regenerator] Blight Lich`). Đã thử bấm sẵn chiêu `MAN` (`CHỜ`), `TẠM DỪNG [SPACE]`, đi từng `Bước`, đổi tốc độ `1x -> 2x`, mở **F3 Explainable AI**. Hàng sau (Celine, Rumy) bị dồn sát thương gục ở Turn 3; Roy & Kalvin gục tiếp; riêng Arthur tự tạo giáp cầm cự 1v2 kéo dài tới **Turn 16** mới thua.
- **Kết quả Run 1:** Thua tại **Tầng 3 (Tinh Anh)** | 1 trận thắng | 2 Di vật | Thu về **`+30 Crown Shards`** (giữ 100%).

### Run 2 — 1/80 Meta (`Lời Thề Chiến Đoàn Lv.1` nâng bằng 15 Shards kiếm được)
1. **Tầng 1 — Chiến Đấu:** Thắng, nhận **`Executioner Seal`** (tốc độ `4x`).
2. **Tầng 2 — Phục Kích:** Thắng, nhận **`Arcane Overload`**.
3. **Tầng 3 — Chiến Đấu (Thường):** Thắng trọn vẹn 100% HP kèm giáp, nhận **`Shatter Frost`**.
4. **Tầng 4 — Hồi Phục:** Hồi đầy 100% HP toàn đội, giảm Tha Hóa xuống `35%`.
5. **Tầng 5 — `Boss: The Warden` (`Phòng Thí Nghiệm • Mưa Axit`):** Đội hình hạ gục được **`The Warden` qua đủ 3 Phase (`0/653`) ở Turn 4**, nhưng gục sát nút trước 2 lính hộ vệ còn lại (`[Armored] Orc Raider` & `Blight Lich` + sát thương Mưa Axit) ở Turn 6–7.
- **Kết quả Run 2:** Thua tại **Tầng 5 (Boss)** | 3 trận thắng | 3 Di vật | Thu về **`+96 Crown Shards`** (tổng kho `111 Shards`).

### Kiểm thử Cây Kỹ Năng & Meta-Progression
- Dùng 111 Shards kiếm được để nâng đa nhánh/đa tầng lên **6/80** (`R0 Lv.1`, `M1 Lv.2`, `M2 Lv.1`, `G1 Lv.1`, `H1 Lv.1`).
- Kiểm tra trạng thái khóa điều kiện (`CẦN M2 >= LV.2`), trạng thái thiếu tài nguyên (`THIẾU CROWN SHARDS (16/25)`).
- Bấm **`TẨY ĐIỂM (+110)`** -> hoàn trả chính xác 100% (`+110 Shards`), tổng kho về đúng **`126 Shards`**, toàn bộ node reset về `0/80`.

### Tình trạng Console toàn phiên (cursor `265` -> `285`)
- **Runtime Errors / Exceptions từ game:** **`0`** *(chỉ có 1 log error `seq 266` do gõ nhầm lệnh CLI `scene list` trước khi vào Play Mode)*.
- **Runtime Warnings từ game:** **`19`** (`seq 267`–`285`) — toàn bộ cùng 1 lỗi: thiếu ký tự Unicode `\u2605` (`★`) trong font `Tektur-Bold SDF` trên `OverheadNameLabel` khi hiển thị tên Boss `The Warden`.

---

## 2. Bảng chấm điểm khách quan (Thang 1–10)

| Tiêu chí | Điểm | Nhận xét ngắn gọn |
| :--- | :---: | :--- |
| **Gameplay & Chiều sâu chiến thuật** | **7.0 / 10** | Khung 3×3 + Chính sách AI 3 trục + `AUTO/SEMI/MAN` + Di vật Rủi ro/Chợ Đen đổi HP có nền tảng chiến thuật rất tốt. Trừ điểm vì `MAN` mới chỉ là bấm hẹn chiêu (`CHỜ`) chưa chọn được mục tiêu trực tiếp, thiếu giải thích luật 3 hàng và cơ chế Tha Hóa. |
| **Độ lôi cuốn & Giá trị chơi lại ("One More Run")** | **6.5 / 10** | Vòng lặp *Thua -> Giữ 100% Shards -> Nâng Cây Kỹ Năng -> Chơi lại* rất cuốn (đặc biệt sau khi suýt thắng Boss). Trừ điểm mạnh vì **bản đồ Map 1 tĩnh 100% qua mọi Run**, không khóa nhánh tuyến đường, và nút `Hồi Phục` không có lựa chọn chiến thuật. |
| **Cân bằng độ khó & Nhịp độ (Pacing)** | **6.0 / 10** | Độ khó nhảy bậc quá gắt giữa **Tầng 3 Thường** (thắng full HP) và **Tầng 3 Tinh Anh** (4 Elite xóa sổ đội). Có tốc độ `1x/2x/4x` rất tốt, nhưng khi chỉ còn Arthur 1v2 trận đấu lê thê ~12 lượt mà không có nút Đầu hàng/Bỏ qua. Kalvin quá vượt trội sát thương (MVP cả 2 Run: `823` và `1065` DMG). |
| **Giao diện (UI) & Trải nghiệm người dùng (UX / Readability)** | **5.5 / 10** | Bố cục tổng thể sạch, nhưng nhiều lỗi hiển thị ảnh hưởng trực tiếp trải nghiệm: HUD & Boss Bar bị lệch pha thời gian (spoil kết quả lượt), khung `SHARDS` ở Cây Kỹ Năng bị bẹp 12px, F3 cắt mất quái thứ 4 và đè HUD, nhãn `SAU/TRƯỚC` che tên tướng, tên quái Tinh Anh đè nát nhau, độ tương phản chữ trắng/vàng kém. |
| **Đồ họa, Animation & Game Feel (VFX/Juice)** | **7.0 / 10** | Key art Main Menu đẹp, sprite pixel chibi giàu biểu cảm (nhăn mặt khi dính AoE, tấn công rõ ràng), thanh Khiên trắng chồng trên HP dễ nhìn, Boss 3 Phase có cao trào. Trừ điểm vì **lệch tông địa danh vs nền** (`Khu Công Nghiệp`, `Phòng Thí Nghiệm • Mưa Axit` nhưng nền là đền rừng nắng đẹp không mưa), lệch font logo, lạm dụng nút màu đỏ. |
| **Độ ổn định kỹ thuật** | **8.5 / 10** | **0 crash, 0 exception, 0 softlock** xuyên suốt 2 Run đầy đủ, Save/Load đa slot & tính toán Shards/Respec chuẩn xác. Chỉ trừ điểm vì 19 warning thiếu glyph `★` và lỗi desync giữa `BattleState` với diễn hoạt. |

### Điểm tổng thể: **6.8 / 10**

> **Nhận định thẳng thắn:** *"Nếu mua/tải game này trên Steam/Itch.io, tôi có tiếp tục chơi sau 30 phút đầu không? Vì sao?"*  
> **Tôi sẽ chơi qua 30–60 phút đầu để hạ gục bằng được Boss The Warden và thử build Cây Kỹ Năng**, vì vòng lặp giữ 100% Shards + Chợ Đen đổi HP + bảng F3 mổ xẻ AI thật sự có bản sắc. **Nhưng tôi sẽ dừng lại sau 1–2 giờ nếu game giữ nguyên bản hiện tại**, bởi bản đồ Map 1 lặp lại y hệt mỗi lần chơi, HUD spoil trước kết quả chết/sống làm tụt cảm xúc giao tranh, và nhiều lỗi đè chữ/bẹp khung UI khiến cảm giác hoàn thiện chưa đạt chuẩn phát hành.

---

## 3. Điểm Tích Cực (Điểm sáng cần giữ & phát huy)

1. **Explainable AI (F3) chất lượng cao và thực sự thú vị:** Hiển thị rõ chiến thuật đội hình 2 phe (`Bảo Vệ Hàng Sau` vs `Tập Trung Hỏa Lực`), điểm thành phần từng mục tiêu (`Đe dọa`, `Giá trị`, `Kết liễu`, `Dễ tổn thương`, `Ưu tiên vai trò`, `Lệnh đội`, `Trừ rủi ro`) và điểm hành động ([playtest_25_f3_debug.png](Screenshots/playtest_25_f3_debug.png), [playtest_27_step2_2x.png](Screenshots/playtest_27_step2_2x.png)). Thông báo địch đổi chiến thuật giữa trận tạo cảm giác đối thủ thông minh.
2. **Chợ Đen trả bằng HP & Di vật Rủi ro giàu tính đánh đổi:** Đổi `-10% / -18% HP toàn đội` lấy Di vật hoặc chỉ số Class kèm xem trước lượng máu mất ([playtest_20_black_market.png](Screenshots/playtest_20_black_market.png)), cùng các Di vật Rủi ro như `Cursed Crown` và `Blood Contract` ([playtest_18_f1_reward.png](Screenshots/playtest_18_f1_reward.png)) mang lại cảm giác *Risk vs Reward* đúng chất Roguelite.
3. **Cây Kỹ Năng 5 cột dọc gọn gàng & Respec 100% miễn phí:** Thiết kế 1 nút gốc tỏa xuống 5 cột tướng dễ theo dõi, không rối chữ; mở khóa từng tầng có đường nối phát sáng vàng rõ ràng và Tẩy điểm hoàn trả đủ 100% ([playtest_35_skill_tree_r0_lv1.png](Screenshots/playtest_35_skill_tree_r0_lv1.png), [playtest_44_skill_tree_multi.png](Screenshots/playtest_44_skill_tree_multi.png)).
4. **Bảng Tổng kết Run tạo động lực "One More Run" mạnh:** Thống kê đủ 3 chỉ số cho cả 5 tướng (`Sát thương`, `Chịu đòn`, `Hồi/Giáp`), tôn vinh `MVP`, báo giữ 100% Crown Shards và đặt thẳng nút `CÂY KỸ NĂNG` + `CHƠI LẠI` ([playtest_32_run1_summary.png](Screenshots/playtest_32_run1_summary.png), [playtest_43_run2_summary.png](Screenshots/playtest_43_run2_summary.png)).
5. **Boss 3 Phase kịch tính & Sprite nhân vật có hồn:** `The Warden` có thanh Boss HP/Phase riêng, có chuyển Phase giữa trận; các tướng có biểu cảm bị đánh rất sinh động ([playtest_40_boss_combat.png](Screenshots/playtest_40_boss_combat.png)); thanh Khiên trắng cộng dồn trên thanh HP dễ đọc ([playtest_30_elite_outcome.png](Screenshots/playtest_30_elite_outcome.png)).
6. **Chính sách AI Gambit-lite & Multi-Slot Save chỉn chu:** Tùy chỉnh 3 trục hành vi AI cho từng tướng ([playtest_06_ai_policy.png](Screenshots/playtest_06_ai_policy.png)) và quản lý nhiều ô Save hiển thị đủ metadata tiến trình ([playtest_04_save_modal.png](Screenshots/playtest_04_save_modal.png), [playtest_46_load_slot_modal.png](Screenshots/playtest_46_load_slot_modal.png)).

---

## 4. Điểm Tiêu Cực & Nỗi đau người chơi

### A. Về Gameplay & Trải nghiệm

| Vấn đề | Chuyện gì xảy ra -> Gây khó chịu ra sao | Minh chứng |
| :--- | :--- | :--- |
| **HUD & F3 spoil tương lai** | Core giải xong cả lượt rồi mới chạy animation, nhưng thẻ tướng góc dưới, skill CD, Boss HP Bar và chỉ số F3 lại đọc thẳng state cuối lượt -> thẻ báo Celine/Rumy chết (`0/165`, `0/180`) trong khi trên sàn cả hai vẫn đang sống và chưa bị đánh. Làm mất sạch kịch tính trận đấu. | [playtest_24_elite_combat_vfx.png](Screenshots/playtest_24_elite_combat_vfx.png), [playtest_29_elite_action2.png](Screenshots/playtest_29_elite_action2.png), [playtest_40_boss_combat.png](Screenshots/playtest_40_boss_combat.png) |
| **Manual chưa chọn được mục tiêu** | Đặt chiêu sang `MAN` và bấm orb chỉ gắn nhãn `CHỜ`, không cho chỉ định mục tiêu cụ thể. Người chơi chiến thuật muốn tự tay khống chế/kết liễu đúng 1 con quái nguy hiểm bị thiếu quyền chủ động. | [playtest_23_manual_skill_click.png](Screenshots/playtest_23_manual_skill_click.png) |
| **Bản đồ tĩnh & Không khóa nhánh** | Map 1 giống hệt nhau 100% giữa các Run; mọi cột đều có đường dọc nối thông làn trên/dưới nên chọn nhánh nào cũng nhảy qua làn kia được -> triệt tiêu yếu tố chiến lược chọn tuyến đường và giảm mạnh giá trị chơi lại. | [playtest_13_world_map.png](Screenshots/playtest_13_world_map.png), [playtest_21_world_map_f3.png](Screenshots/playtest_21_world_map_f3.png), [playtest_36_run2_map.png](Screenshots/playtest_36_run2_map.png) |
| **Thiếu hướng dẫn luật chơi cốt lõi** | Không giải thích quy tắc hàng `TRƯỚC/GIỮA/SAU`, khái niệm `"đồng đội lộ tuyến"`, tác hại của `THA HÓA: xx%`, cũng không thông báo cơ chế tự hồi máu sau khi thắng trận. Người chơi mới phải đoán mò. | [playtest_05_formation.png](Screenshots/playtest_05_formation.png), [playtest_19_world_map_f2.png](Screenshots/playtest_19_world_map_f2.png) |
| **`Hồi Phục` & `Phục Kích` thiếu điểm nhấn** | Bấm `Hồi Phục` chỉ hồi máu ngay lập tức mà không có bảng chọn (Nghỉ vs Nâng cấp) hay thông báo lượng hồi/giảm Tha Hóa. `Phục Kích` Tầng 2 dùng lại đúng 3 loại quái & nền của Tầng 1, phe ta vẫn đi trước. | [playtest_37_f2_ambush.png](Screenshots/playtest_37_f2_ambush.png), [playtest_38_rest_fountain.png](Screenshots/playtest_38_rest_fountain.png) |
| **AI hồi máu nghi chọn sai mục tiêu & Trận thua lê thê** | F3 ghi Rumy dùng `Emergency Heal` lên chính mình (`119/180 HP`) khi Celine tụt xuống `51/165 HP`. Khi đội chỉ còn Arthur 1v2, Arthur tự tạo giáp kéo dài ~12 lượt (tới Turn 16) mà không có nút Đầu hàng. | [playtest_25_f3_debug.png](Screenshots/playtest_25_f3_debug.png), [playtest_30_elite_outcome.png](Screenshots/playtest_30_elite_outcome.png) |
| **Thiếu nút Bỏ qua Di vật & Xác nhận Tẩy điểm** | Bắt buộc phải lấy 1 trong 3 Di vật sau trận (kể cả khi toàn Di vật Rủi ro không hợp build). Bấm `TẨY ĐIỂM` xóa sạch toàn bộ điểm đã nâng ngay lập tức không hỏi xác nhận. | [playtest_18_f1_reward.png](Screenshots/playtest_18_f1_reward.png), [playtest_45_skill_tree_respec.png](Screenshots/playtest_45_skill_tree_respec.png) |

### B. Về Giao diện & Hình ảnh

| Vấn đề | Chuyện gì xảy ra -> Gây khó chịu ra sao | Minh chứng |
| :--- | :--- | :--- |
| **Tên quái Tinh Anh đè nát nhau & Boss che lính sau** | Prefix dài làm `[Armored] Ogre Bastion 475/475` và `[Regenerator] Blight Lich 264/264` đè lên nhau không đọc được HP. `The Warden` che mất 90% thân người `[Armored] Orc Raider` đứng sau. | [playtest_22_elite_start.png](Screenshots/playtest_22_elite_start.png), [playtest_39_boss_start.png](Screenshots/playtest_39_boss_start.png) |
| **Lỗi ô vuông `□` trên tên Boss** | `OverheadNameLabel` hiện `□ The Warden (653/653)` do font `Tektur-Bold SDF` thiếu glyph `★`. | [playtest_39_boss_start.png](Screenshots/playtest_39_boss_start.png) |
| **Khung `SHARDS` & `ĐÃ NÂNG` bị ép bẹp 12px** | Hai thanh thông số góc trên phải trong `CÂY KỸ NĂNG` bị nén dẹt thành dải ngang 12px cắt ngang chữ và biểu tượng. | [playtest_33_skill_tree_30shards.png](Screenshots/playtest_33_skill_tree_30shards.png), [playtest_44_skill_tree_multi.png](Screenshots/playtest_44_skill_tree_multi.png) |
| **Lệch tông tên địa danh & bối cảnh** | `Khu Công Nghiệp` nghe hiện đại trên nền tường thành trung cổ; `Phòng Thí Nghiệm • Mưa Axit` nhưng nền lại là đền đá rừng xanh nắng đẹp, không có VFX mưa. | [playtest_22_elite_start.png](Screenshots/playtest_22_elite_start.png), [playtest_39_boss_start.png](Screenshots/playtest_39_boss_start.png) |
| **Độ tương phản chữ kém & Lưới địch tàng hình** | Chữ trắng `E:50` trên thanh Energy vàng chói rất khó đọc; tên tướng/quái không có nền tối nên chìm vào nền cát vàng; lưới 3×3 phe địch gần như biến mất trên nền đá sáng Tầng 1–2. | [playtest_14_combat_f1_start.png](Screenshots/playtest_14_combat_f1_start.png), [playtest_17_f3_explainable_ai.png](Screenshots/playtest_17_f3_explainable_ai.png) |
| **Lẫn lộn thuật ngữ & lạm dụng nút màu đỏ** | 3 tên gọi (`Năng Lượng`, `Energy`, `Mana`) và cặp `Defense` / `Armor` xuất hiện cùng lúc trên bảng Chi tiết Tướng; màu đỏ cảnh báo dùng tràn lan cho nút điều hướng bình thường (`Đội hình`, `Cây Kỹ Năng`, `Lưu Game`, `< Trước`, `Tiếp >`). | [playtest_03_save_slot_or_new.png](Screenshots/playtest_03_save_slot_or_new.png), [playtest_06_ai_policy.png](Screenshots/playtest_06_ai_policy.png), [playtest_07_hero_detail_try1.png](Screenshots/playtest_07_hero_detail_try1.png) |
| **Khả năng nhận diện nút & thao tác rườm rà** | 5 hàng tướng bên phải Trại Chiến Đoàn không bấm được; đọc từng chiêu trong Chi tiết Tướng phải bấm mở/đóng popover thay vì hover; trên World Map node đang mở khóa quá mờ và chữ `XONG` bị trượng Kalvin che; 2 chiêu của Rumy dùng trùng icon; tiêu đề Main Menu dùng font pixel lệch tông với key art và nút phẳng. | [playtest_01_main_menu.png](Screenshots/playtest_01_main_menu.png), [playtest_08_hero_detail_skill.png](Screenshots/playtest_08_hero_detail_skill.png), [playtest_12_formation_drag.png](Screenshots/playtest_12_formation_drag.png), [playtest_19_world_map_f2.png](Screenshots/playtest_19_world_map_f2.png) |

---

## 5. Danh sách Bug / Lỗi UI / Lỗi kỹ thuật

*(Không có lỗi `Blocker` gây crash hoặc softlock).*

| Mức độ | ID | Tên lỗi | Cách tái hiện & Minh chứng |
| :---: | :--- | :--- | :--- |
| **Major** | `BUG-01` | **Lệch pha thời gian hiển thị (Future-State Spoiler Desync)** | Vào bất kỳ trận nào -> `BẮT ĐẦU` -> `TẠM DỪNG` giữa lượt hoặc quan sát Turn 3 Tinh Anh / Boss. Thẻ HP/Energy góc dưới, cooldown chiêu, Boss HP Bar và chỉ số F3 nhảy trước sang cuối lượt trong khi sprite vẫn đang diễn hoạt đầu lượt ([playtest_24](Screenshots/playtest_24_elite_combat_vfx.png), [playtest_29](Screenshots/playtest_29_elite_action2.png), [playtest_40](Screenshots/playtest_40_boss_combat.png)). |
| **Major** | `BUG-02` | **Panel F3 cắt ngang tab quái thứ 4 & đè lên HUD kỹ năng** | Vào trận Tinh Anh (4 địch) -> bấm `F3`. Tên `[Armored] Goblin C...` bị xén cụt, `[Regenerator] Blight Lich` văng khỏi khung không chọn được; đáy panel F3 che thanh thông tin tướng và nút `Chiến thuật` ([playtest_25](Screenshots/playtest_25_f3_debug.png)). |
| **Major** | `BUG-03` | **Thanh `SHARDS` & `ĐÃ NÂNG` trong Cây Kỹ Năng bị bẹp 12px** | Mở `CÂY KỸ NĂNG` từ Trại hoặc màn Tổng kết Run. Hai badge góc trên phải bị ép chiều cao còn 12px và báo `TMP [OVERFLOW!]` ([playtest_33](Screenshots/playtest_33_skill_tree_30shards.png), [playtest_44](Screenshots/playtest_44_skill_tree_multi.png)). |
| **Major** | `BUG-04` | **Thiếu glyph `\u2605` (`★`) trên tên Boss & spam 19 Console Warning** | Vào trận `Boss: The Warden`. Đầu Boss hiện `□ The Warden` và Console log 19 warning `The character with Unicode value \u2605 was not found in [Tektur-Bold SDF]` ([playtest_39](Screenshots/playtest_39_boss_start.png)). |
| **Major** | `BUG-05` | **AI Rumy chọn mục tiêu `Emergency Heal` bất thường** | Vào Tầng 3 Tinh Anh -> để địch bắn Celine tụt còn `51/165` -> mở F3 xem quyết định lượt 1 của Rumy: ghi `Emergency Heal -> Rumy` (`119/180`) thay vì Celine ([playtest_25](Screenshots/playtest_25_f3_debug.png)). |
| **Minor** | `BUG-06` | **Banner chiến thuật phe địch đè lên Turn Order Strip khi đánh Boss** | Đánh `Boss: The Warden` tới Turn 4 khi phe địch đổi chiến thuật -> dải chữ đỏ đè lên mép trên ảnh chân dung Turn Order ([playtest_41](Screenshots/playtest_41_boss_outcome.png)). |
| **Minor** | `BUG-07` | **Nhãn hàng `SAU`, `TRƯỚC` che khuất tên tướng trong Xếp đội hình** | Mở `ĐỘI HÌNH & CHIẾN THUẬT` -> nhãn `SAU` và `TRƯỚC` đè hoàn toàn lên tên Celine và Arthur; thanh HP của Roy đè lên chân Arthur ([playtest_05](Screenshots/playtest_05_formation.png)). |
| **Minor** | `BUG-08` | **Tooltip của `ModePill` không tự làm mới khi click đổi chế độ** | Trong trận -> chọn Kalvin -> rê chuột vào `ModePill` của `Disable Frost` và bấm đổi `SEMI -> MAN` -> nút đổi thành `MAN` nhưng tooltip vẫn giữ text `SEMI` ([playtest_15](Screenshots/playtest_15_kalvin_man.png)). |
| **Minor** | `BUG-09` | **Tâm nút gốc `Node_R0` trong Cây Kỹ Năng không nhận Raycast (`raycast_hits=0`)** | Mở Cây Kỹ Năng -> chọn 1 node bất kỳ -> thử click đúng vùng giữa khung `Lời Thề Chiến Đoàn`. |
| **Minor** | `BUG-10` | **Lỗi UI/văn bản nhỏ rải rác** | Mô tả `Crimson Cleave` sát đáy & cờ `[OVERFLOW!]` ([playtest_11](Screenshots/playtest_11_roy_overflow.png)); đốm tròn lạ trong nút `ĐÓNG` của popover Chi tiết Tướng ([playtest_08](Screenshots/playtest_08_hero_detail_skill.png)); World Map vẫn ghi `TẦNG 1` sau khi đã xong Tầng 1 ([playtest_19](Screenshots/playtest_19_world_map_f2.png)); SFX mặc định `51%` ([playtest_02](Screenshots/playtest_02_settings.png)); lặp tag `[Hỗ trợ]`/`[Cận chiến]` 2 lần trong thẻ chiêu; bảng `CHIẾN THẮNG TRẬN ĐẤU!` quá trống trải không hiện Shards vừa nhận ([playtest_17](Screenshots/playtest_17_f3_explainable_ai.png)). |

---

## 6. Đề xuất Cải thiện theo thứ tự ưu tiên

### P0 — Làm ngay (Ảnh hưởng trực tiếp trải nghiệm cốt lõi)
- [ ] **Đồng bộ HUD / Boss Bar / F3 theo đúng dòng sự kiện của `CombatEventPresenter`:**
  - *Vấn đề:* Thẻ tướng, CD, Boss Bar và F3 đọc trực tiếp `BattleState` cuối lượt nên spoil kết quả trước animation.
  - *Tác động:* Phá vỡ cảm giác kịch tính và tạo cảm giác game bị lỗi hiển thị.
  - *Giải pháp:* Tạo lớp trạng thái hiển thị `VisualUnitSnapshot` (HP, Shield, Energy, CD, IsAlive) trong Presentation, chỉ cập nhật khi `CombatEventPresenter` phát từng sự kiện; đồng thời chụp snapshot đầu hành động lưu vào `AIDecisionRecord` để F3 hiển thị đúng ngữ cảnh lúc AI ra quyết định.
- [ ] **Sửa dứt điểm cụm lỗi vỡ/đè UI lớn (`BUG-02`, `BUG-03`, `BUG-04`, `BUG-06`, `BUG-07`, `BUG-09`):**
  - *Vấn đề:* Khung `SHARDS`/`ĐÃ NÂNG` bẹp 12px; F3 cắt mất địch thứ 4 & đè HUD; Boss hiện `□` & 19 warning; tên quái Tinh Anh đè nhau; Boss che lính sau; chữ trắng chìm nền sáng; `Node_R0` mất raycast tâm.
  - *Tác động:* Quyết định trực tiếp ấn tượng chuyên nghiệp trong 5 phút đầu chơi.
  - *Giải pháp:*
    1. Gán `minHeight/preferredHeight = 38–42` cho 2 badge header `MetaSkillTreeModalCanvas` và bật `raycastTarget = true` trên nền `Node_R0`.
    2. Trong `AIDebugOverlayUI`: cho danh sách tab địch wrap nhiều dòng (bỏ bớt prefix dài) và giới hạn đáy panel trên `BottomRightSkillPanel`.
    3. Bỏ ký tự `★` (thay bằng sprite icon Boss hoặc thêm `\u2605` vào fallback font `Tektur-Bold SDF`).
    4. Tăng giãn cách hàng dọc trên lưới 3×3, đẩy nhãn `SAU/GIỮA/TRƯỚC` lên cao hơn hàng 1, chuyển prefix `[Armored]/[Berserker]` thành icon badge thay vì chữ dài trên `OverheadNameLabel`.
    5. Thêm nền tối bán trong suốt hoặc viền đen dày cho tên/HP trên chiến trường và text `E:xx` trên thanh Energy vàng; dịch chuyển banner chiến thuật địch xuống dưới Turn Order Strip khi có Boss Bar.
- [ ] **Kiểm tra logic `Emergency Heal` của Rumy & thống nhất thuật ngữ:**
  - *Vấn đề:* Rumy tự hồi cho mình khi Celine thấp máu hơn; dùng lẫn lộn `Năng Lượng` / `Energy` / `Mana` và `Defense` / `Armor`.
  - *Tác động:* Tránh ức chế do AI đồng minh đánh sai mô tả và giúp người chơi mới không bị rối thuật ngữ.
  - *Giải pháp:* Đảm bảo `Emergency Heal` tính đúng tỷ lệ `%HP` của toàn bộ đồng minh tại thời điểm Rumy hành động; thống nhất 1 tên **`Năng Lượng (EN)`** toàn game và đổi `Armor` thành `Khiên Khởi Đầu` (hoặc ẩn nếu bằng 0).

### P1 — Nên làm sớm (Tăng mạnh độ cuốn & độ mượt)
- [ ] **Bổ sung chọn mục tiêu thủ công thật sự & nút Đầu hàng/Rút lui:**
  - *Vấn đề:* Chế độ `MAN` mới chỉ hẹn chiêu (`CHỜ`); trận thua chắc (Arthur 1v2) kéo dài 12 lượt không bỏ qua được.
  - *Tác động:* Thỏa mãn fan Tactical RPG cần quyền kiểm soát và loại bỏ thời gian chết gây chán.
  - *Giải pháp:* Cho phép bấm chiêu -> bấm trực tiếp vào địch/đồng minh hợp lệ để khóa mục tiêu (có đường ngắm trực quan); thêm nút `Đầu Hàng` trong menu Cài Đặt hoặc góc trên khi đang giao tranh.
- [ ] **Nâng cấp World Map theo chuẩn Roguelite (Procedural + Khóa nhánh + Lựa chọn tại `Hồi Phục`):**
  - *Vấn đề:* Map 1 cố định 100%, nhảy làn tự do ở mọi tầng, `Hồi Phục` không có tương tác.
  - *Tác động:* Đòn bẩy lớn nhất để tăng giá trị chơi lại ("One More Run").
  - *Giải pháp:* Sinh ngẫu nhiên node Tầng 2–4 theo seed mỗi Run; bỏ đường nối dọc giữa 2 làn để buộc người chơi cam kết tuyến đường; mở modal ở `Hồi Phục` cho chọn **Nghỉ Ngơi (Hồi 40% HP & -15% Tha Hóa)** hoặc **Rèn Luyện (+8% ATK cho 1 tướng hết Run)**; làm nổi bật node khả dụng bằng hiệu ứng sáng/mũi tên chỉ dẫn và làm tối node chưa mở.
- [ ] **Hoàn thiện UX nhập môn & an toàn thao tác:**
  - *Vấn đề:* Chưa giải thích luật 3 hàng & `Tha Hóa`; không có nút Bỏ qua Di vật; `TẨY ĐIỂM` không hỏi xác nhận; không mở nhanh Chi tiết Tướng từ Trại Chiến Đoàn và không chỉnh Đội hình từ World Map.
  - *Tác động:* Giảm độ dốc học game 15 phút đầu và tránh sai sót thao tác.
  - *Giải pháp:* Thêm tooltip cho `SAU/GIỮA/TRƯỚC` và `THA HÓA`; thêm nút `Bỏ qua (+10 Shards)` ở bảng Di vật; thêm popup xác nhận trước khi `TẨY ĐIỂM`; cho phép bấm thẳng vào hàng tướng ở Trại Chiến Đoàn và thêm nút `Đội hình` trên World Map; chuyển xem chiêu trong Chi tiết Tướng sang hover tooltip thay vì bắt bấm đóng từng popover.

### P2 — Nâng tầm (Hướng tới chất lượng thương mại)
- [ ] **Đồng bộ mỹ thuật, tên địa danh, VFX thời tiết & hệ màu nút:**
  - *Vấn đề:* Tên `Khu Công Nghiệp`, `Phòng Thí Nghiệm • Mưa Axit` lệch tông bối cảnh; logo pixel lệch tông với key art; nút đỏ dùng tràn lan; 2 chiêu Rumy trùng icon; Settings chỉ có 2 độ phân giải.
  - *Tác động:* Đưa cảm giác thẩm mỹ và sự nhập tâm lên chuẩn game indie thương mại.
  - *Giải pháp:* Đổi tên địa danh đậm chất Dark Fantasy (ví dụ: `Pháo Đài Lò Rèn`, `Thánh Tích Độc Sương`); thêm VFX hạt mưa xanh cho `Mưa Axit`; quy chuẩn bảng màu nút (Vàng đồng = hành động chính, Xanh/Xám thép = điều hướng, Đỏ = chỉ dành cho hành động nguy hiểm/xóa/thoát); vẽ icon riêng cho `Sanctuary Wave` của Rumy; tự động lấy danh sách độ phân giải màn hình trong Settings.
- [ ] **Cân bằng độ khó Tầng 3 Tinh Anh, cơ chế chống cò cưa & sức mạnh 5 tướng:**
  - *Vấn đề:* Bước nhảy độ khó quá lớn từ Tầng 3 Thường sang Tầng 3 Tinh Anh; Kalvin gánh sát thương quá áp đảo; Tank solo dễ kéo dài trận vô tận.
  - *Tác động:* Giúp cả 5 tướng cùng nổi bật và biến ải Tinh Anh thành thử thách có thể thắng bằng chiến thuật ở 0% Meta.
  - *Giải pháp:* Điều chỉnh Tầng 3 Tinh Anh Map 1 xuống 3 quái (hoặc tách cặp affix `[Regenerator]` + `[Armored]`); thêm cơ chế `Huyết Chiến / Mệt Mỏi` tăng sát thương cả 2 phe từ Turn 10 trở đi; cân chỉnh nhẹ hệ số AoE `Meteor Storm` của Kalvin hoặc tăng sức mạnh đơn mục tiêu cho Roy/Celine.
