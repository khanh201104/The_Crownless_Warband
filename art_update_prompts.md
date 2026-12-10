# Bộ 16 Prompt Nâng Cấp Giao Diện Sang Concept 1 (*Chronicle of Iron & Parchment*) Trên Google Flow

> **Mục tiêu:** Dùng trực tiếp từng ảnh gốc trong `D:\art_update\` (`01_MainMenu.png` → `16_BattleDefeatModal.png`) để nâng cấp toàn bộ giao diện lên chuẩn **Concept 1: 32-bit Tactical Pixel Art (Gỗ Óc Chó `#1E1814` • Đồng Cổ Đinh Tán `#D49B42` • Da Thuộc `#EAD8B1` • Sáp Niêm Phong Đỏ `#B82E2E`)**, đồng thời **bảo toàn tuyệt đối số lượng nút, panel, ô dữ liệu và nhãn tiếng Việt hiện có**.

## Hướng dẫn sử dụng nhanh trong Google Flow (`Nano Banana 3`, `16:9`, `2K`)
1. Vào project `art_update` trên Google Flow (`Flow Agent: OFF`, `Image`, `Nano Banana 3`, `16:9`, `x1`).
2. Nhấn `+` (`Add ingredients`) tải lên **ảnh gốc tương ứng** từ `D:\art_update\` (ví dụ `01_MainMenu.png`).
3. *(Khuyên dùng để giữ đồng nhất màu giữa 16 màn hình)*: Kèm thêm ảnh tham chiếu style [`ArtUpdate/concept1_battle_hud.png`](ArtUpdate/concept1_battle_hud.png) hoặc [`ArtUpdate/concept1_full_ui_suite.png`](ArtUpdate/concept1_full_ui_suite.png) và nhắc `@` ảnh style nếu cần, hoặc chạy trực tiếp từng prompt dưới đây (mỗi prompt đã khóa sẵn bảng màu & chất liệu Concept 1).

---

## 01. `01_MainMenu.png` — Main Menu
```text
Redesign the UI and artwork of the uploaded Main Menu screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut wood panels #1E1814, hammered antique brass pixel borders #D49B42 with corner rivets and 3px notched pixel corners, aged parchment #EAD8B1, crimson wax-seal accents #B82E2E, crisp pixel font with 1px dark drop shadow, NO smooth vector shapes or glossy gradients).
STRICT LAYOUT LOCK: Keep the exact same layout, exact object positions, exact Vietnamese text, and the EXACT 4 menu buttons on the left panel:
- Left vertical panel: Keep the broken crown crest emblem, ornate pixel brass title "THE CROWNLESS WARBAND", pixel spear divider, the 4 stacked pixel buttons ("CHƠI MỚI" in hammered gold brass with crossed-swords pixel icon, "TIẾP TỤC CHIẾN DỊCH" in walnut-bronze, "CÀI ĐẶT HỆ THỐNG" in walnut-bronze, "THOÁT GAME" in crimson wax-red), and the bottom subtitle "CHIẾN THUẬT ĐỘI HÌNH 3×3 • AI CHIẾN ĐẤU THÔNG MINH".
- Bottom full-width footer bar: Keep "The Crownless Warband • v2.1 • [ESC] Cài Đặt Hệ Thống".
- Right/Center key art: Restyle the sunset ruined archway, distant castle, the 5 heroes, and the horned Minotaur boss into cohesive, richly detailed 32-bit pixel art matching the pixel UI. Do NOT add, remove, or reorder any buttons or elements.
```

## 02. `02_SettingsModal.png` — Cài Đặt Hệ Thống
```text
Redesign the uploaded Settings Modal screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut wood panels #1E1814, hammered antique brass borders #D49B42 with corner rivets and notched pixel corners, aged parchment accents #EAD8B1, crisp pixel font, NO smooth vector UI).
STRICT LAYOUT LOCK: Keep the dimmed pixel Main Menu backdrop behind and preserve the EXACT modal structure, sections, Vietnamese labels, and exact control count:
- Header: "CÀI ĐẶT HỆ THỐNG" with a thin pixel gold divider line.
- Section "1. ÂM THANH": Two rows ("Hiệu ứng (SFX)" 51% and "Nhạc nền (BGM)" 50%), each with 1 horizontal pixel gold slider and 1 emerald-green pixel button labeled "BẬT".
- Section "2. TỐC ĐỘ DIỄN HOẠT MẶC ĐỊNH": Exactly 3 horizontal pixel buttons ("1x", "2x", and active gold "4x").
- Section "3. HIỂN THỊ": 1 full-width gold pixel button ("Chế độ: Toàn màn hình") above 2 side-by-side pixel buttons ("1920 x 1080" active gold, "1280 x 720" dark walnut).
- Section "4. DỮ LIỆU LƯU TRỮ": 1 crimson pixel button ("Xóa Dữ Liệu Tiến Trình") on the left and helper text "Cẩn trọng: Sẽ xóa toàn bộ Cây Kỹ Năng và File Save." on the right.
- Bottom-right CTA: 1 hammered-gold pixel button "Lưu & Đóng" with a small crimson wax-seal accent. Keep the bottom footer bar. Do NOT add or remove any control.
```

## 03. `03_SaveSlotModal.png` — Danh Sách File Save
```text
Redesign the uploaded Save Slot Modal screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut wood panels #1E1814, hammered antique brass borders #D49B42 with corner rivets and notched pixel corners, aged parchment accents #EAD8B1, crisp pixel typography, NO smooth vector shapes).
STRICT LAYOUT LOCK: Preserve the dimmed pixel Main Menu backdrop, bottom footer bar, and the EXACT modal layout, slot count, and buttons:
- Modal Header: "CHỌN FILE SAVE ĐỂ TIẾP TỤC CHIẾN DỊCH" and subtitle "Mỗi File Save lưu độc lập Cây Kỹ Năng 5 Class, Crown Shards, Đội hình 3×3 & Màn chơi đang dở."
- Central Scroll List: Keep the exact 3 horizontal dark-walnut & brass-rimmed Save Slot cards stacked vertically ("Chiến Đoàn #04", "Chiến Đoàn #01", "Chiến Đoàn #03"), each containing its pixel crown-shard icon on the left, timestamp, Shards/Skill/Run stats, green run-status text, and exactly 2 pixel buttons on the right ("NẠP FILE" in mossy green/gold pixel bevel and "XÓA" in crimson pixel bevel).
- Modal Footer: Hint text "Chọn một thanh File Save bên trên để nạp vào Trại Chiến Đoàn." on the left and exactly 1 walnut-bronze pixel button "ĐÓNG / QUAY LẠI" on the right. Do NOT add extra slots or buttons.
```

## 04. `04_WarbandHub.png` — Trại Chiến Đoàn (Warband Hub)
```text
Redesign the uploaded Warband Hub screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut wood panels #1E1814, hammered antique brass borders #D49B42 with corner rivets, aged parchment #EAD8B1, crisp pixel typography, NO smooth vector UI or smooth anime portraits).
STRICT LAYOUT LOCK: Preserve every panel, card, grid cell, Vietnamese label, and exact button count:
- Left Sidebar ("TRẠI CHIẾN ĐOÀN"): Subheader "CHIẾN ĐOÀN MỚI (CHƯA LƯU SLOT)", shard badge "0 CROWN SHARDS • KỸ NĂNG: 0/80", exactly 6 stacked pixel buttons ("BẮT ĐẦU MÀN MỚI (TẦNG 1)" in hammered gold, "TIẾP TỤC MÀN CHƠI (Chưa có màn dở)" in muted dark wood, "ĐỘI HÌNH & CHIẾN THUẬT", "CÂY KỸ NĂNG", "LƯU GAME", "MENU CHÍNH" in riveted walnut-bronze), and bottom status text.
- Right Panel ("ĐỘI HÌNH RA TRẬN"): Top status box; exactly 5 horizontal Hero Roster Cards ("Arthur (Hộ Vệ)", "Roy (Đấu Sĩ)", "Kalvin (Pháp Sư)", "Celine (Xạ Thủ)", "Rumy (Hỗ Trợ)") with ALL 5 portraits redrawn as crisp 32-bit pixel-art portraits, keeping stats, position tags ("Trước 1", "Trước 2", "Giữa 2", "Sau 1", "Sau 3"), and policy labels ("Cân Bằng • Mặc Định"); bottom mini 3×3 grid ("ĐỘI HÌNH 3×3 (SAU → GIỮA → TRƯỚC)") with all 9 cells (5 occupied with pixel mini-portraits, 4 empty labeled cells).
- Bottom footer bar preserved cleanly.
```

## 05. `05_MetaSkillTreeModal.png` — Cây Kỹ Năng Meta
```text
Redesign the uploaded Meta Skill Tree modal screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut wood panels #1E1814, hammered antique brass borders #D49B42 with corner rivets, aged parchment accents #EAD8B1, crisp pixel font, NO smooth vector UI or anime portraits).
STRICT LAYOUT LOCK: Keep the exact structure, node count, columns, and buttons:
- Top Header: Title "CÂY KỸ NĂNG" on the left; exactly 2 pixel pills on the right ("SHARDS 0" with crystal icon, "ĐÃ NÂNG: 0/80").
- Left/Center Skill Tree Board: Top root card "[R0] Lời Thề Chiến Đoàn" ("Lv. 0/5", 5 progress pips) with pixel brass connector lines branching down to exactly 5 parallel Hero Columns ("Arthur", "Roy", "Kalvin", "Celine", "Rumy" — convert all 5 portraits to crisp pixel-art portraits). Each column has exactly 3 stacked skill nodes ("CHỈ SỐ", "KỸ NĂNG PHỤ", "ULTIMATE") with pixel icons, "0/5", and 5 pip ticks (16 total skill nodes).
- Right Inspector Panel ("CHI TIẾT KỸ NĂNG"): Selected icon, title, subtitle, level text, recessed aged-parchment/walnut description box, cost ladder, prerequisite text, shard cost pill, exactly 1 upgrade button "THIẾU CROWN SHARDS (0/15)", and tip text.
- Bottom Bar: Left button "TẨY ĐIỂM (MIỄN PHÍ)", center tip text, right gold CTA button "ĐÓNG", plus bottom footer bar.
```

## 06. `06_FormationPrep.png` — Chuẩn Bị & Sắp Xếp Đội Hình 3×3
```text
Redesign the uploaded Formation Prep screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" UI chrome: dark walnut panels #1E1814, hammered antique brass borders #D49B42 with corner rivets, aged parchment #EAD8B1, crisp pixel typography, NO smooth vector UI or smooth anime portraits).
STRICT LAYOUT LOCK: Preserve the entire left 2D pixel battlefield (sunlit ruined courtyard, glowing cyan 3×3 grid, 5 chibi pixel heroes) while upgrading the "SAU / GIỮA / TRƯỚC" tabs and hero overhead bars into crisp pixel badges, and keep the EXACT right panel structure and controls:
- Top Banner: Dark walnut & hammered brass pixel ribbon reading "CHUẨN BỊ & SẮP XẾP ĐỘI HÌNH 3×3" and subtitle.
- Right Floating Panel:
  * Top row: Exactly 5 hero selector tabs ("Arthur Trước 1", "Roy Trước 2", "Kalvin Giữa 2", "Celine Sau 1", "Rumy Sau 3") with pixel-art portraits.
  * Middle info box: Selected hero pixel portrait ("Arthur (Hộ Vệ) • Vị trí: Trước • Ô 1"), stats, and policy summary.
  * "KỸ NĂNG & CHẾ ĐỘ KÍCH HOẠT": Exactly 2 skill rows ("Protect Ally" and "Bastion Shield") with pixel icons and 2 toggle buttons labeled "AUTO".
  * Recessed aged-parchment/dark tactical rules box.
  * Bottom 2×2 grid of EXACTLY 4 pixel buttons: "CHIẾN THUẬT" (gold), "MẶC ĐỊNH" (crimson red), "LƯU ĐỘI HÌNH" (gold), "VỀ TRẠI" (walnut-bronze), plus bottom hint line.
```

## 07. `07_HeroDetailModal.png` — Chi Tiết Nhân Vật
```text
Redesign the uploaded Hero Detail Modal screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut wood #1E1814, hammered antique brass borders #D49B42 with corner rivets, aged parchment accents #EAD8B1, crisp pixel font, NO smooth vector frames).
STRICT LAYOUT LOCK: Keep the dimmed pixel Formation Prep backdrop and preserve the exact 3-column modal layout, item count, and buttons:
- Header Bar: Left "<" pixel arrow button, "ROY", role badge "Đấu Sĩ", position badge "Trước • Ô 2", right ">" pixel arrow button, and top-right crimson pixel "X" close button.
- Left Column: "CÂY KỸ NĂNG" with 4 stacked skill rows (each with pixel icon + "Chưa mở" tag); below it "CHIÊU CHIẾN ĐẤU" with exactly 3 square pixel skill buttons ("Heavy Slash", "Stunning Blow", "Crimson Cleave").
- Center Column: Keep the pixel chibi Roy sprite standing on a spotlight stone/parchment pedestal, "HP Hiện Tại 250 / 250 (100%)" with segmented green pixel HP bar, and "Năng Lượng Khởi Đầu 0 / 100" with gold pixel Energy bar.
- Right Column ("CHỈ SỐ"): Exactly 6 stacked stat rows ("HP: 250", "Tấn Công: 38", "Phòng Thủ: 18", "Tốc Độ: 14", "Khiên Khởi Đầu: 0", "Năng Lượng (EN): 0").
- Bottom Strip: "DI VẬT HIỆN CÓ: Chưa thu thập Di vật trong lượt chơi này". Do NOT add or remove any slot.
```

## 08. `08_AI_PolicyModal.png` — Thiết Lập Chiến Thuật AI
```text
Redesign the uploaded AI Policy Modal screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut panels #1E1814, hammered antique brass borders #D49B42 with corner rivets, aged parchment #EAD8B1, crisp pixel typography, NO smooth vector UI or anime portraits).
STRICT LAYOUT LOCK: Keep the dimmed pixel Formation Prep backdrop and preserve the exact modal layout, tabs, and buttons:
- Header: "CHIẾN THUẬT", label "Phong cách tổng:", and 1 dropdown button "Mặc Định ▼".
- Hero Tabs Row: Exactly 5 hero tabs ("Arthur" highlighted, "Roy", "Kalvin", "Celine", "Rumy") with crisp pixel-art portraits, plus the stat summary line below.
- Policy Rows: Exactly 3 horizontal policy cards stacked vertically ("1. PHONG CÁCH: Cân Bằng", "2. MỤC TIÊU: Mặc Định", "3. ĐIỀU KIỆN CHIÊU: Luôn Dùng"), each containing its description and exactly 2 pixel stepper buttons ("< Trước" and "Tiếp >") on the right (6 stepper buttons total).
- Bottom CTA: Exactly 1 centered hammered-gold pixel button "Lưu & Đóng" with a crimson wax-seal emblem. Do NOT add or omit any buttons.
```

## 09. `09_CampaignWorldMap.png` — Bản Đồ Chiến Dịch
```text
Redesign the UI overlay, node badges, and portraits of the uploaded Campaign World Map screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut wood #1E1814, hammered antique brass borders #D49B42 with corner rivets, aged parchment tags #EAD8B1, crisp pixel font, NO smooth vector UI or smooth anime portraits).
STRICT LAYOUT LOCK: Preserve the 16-bit pixel tilemap terrain, stone brick roads, map props, character sprite on path, and the EXACT count and position of all UI objects and nodes:
- Top Full-Width Header Bar: Left label "MAP 1: BIÊN GIỚI • TẦNG 1"; center 2 resource pills ("0 Vàng", "0 Shards"); right exactly 4 pixel buttons ("Chiến thuật", "Đội Hình", "Lưu Run", "Cài Đặt").
- Map Encounter Nodes (EXACT 8 nodes in their exact positions): Restyle all node nameplate tags into readable aged-parchment / dark walnut pixel banners with brass trim ("Chiến Đấu", "Kho Báu", "Phục Kích", "Tinh Anh", "Chiến Đấu", "Tinh Anh", "Cửa Hàng", "Boss: The Warden"), keeping active nodes bright and locked/upcoming nodes subtly shaded yet clearly legible.
- Bottom-Left Dock: Exactly 5 Hero HP Cards ("Arthur 320/320 HP", "Roy 250/250 HP", "Kalvin 175/175 HP", "Celine 165/165 HP", "Rumy 180/180 HP") with pixel-art portraits and segmented pixel green HP bars.
- Bottom-Right Dock: "DI VẬT: Chưa có Di vật" and the 5-icon pixel map legend ("Thường", "Tinh Anh", "Kho Báu", "Cửa Hàng", "Boss").
```

## 10. `10_ActiveBattle_HUD.png` — Battle HUD (Chiến Đấu Tầng 1)
```text
Redesign ONLY the UI chrome, portraits, bars, and skill icons of the uploaded Active Battle HUD screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: weathered dark walnut panels #1E1814, hammered antique brass borders #D49B42 with corner rivets and notched pixel corners, aged parchment #EAD8B1, crimson wax seal #B82E2E, crisp pixel typography, NO smooth vector UI or smooth anime portraits).
STRICT LAYOUT LOCK: Keep the sunlit ruined stone courtyard pixel arena (~75% center), the glowing cyan 3×3 ally grid with 5 chibi heroes, and the glowing crimson 3×3 enemy grid with 3 enemies (restyling overhead unit HP bars to crisp pixel bars), and preserve the EXACT HUD clusters and object counts:
- Top-Left: 1 walnut & brass pixel plaque ("CHIẾN ĐẤU | Tầng 1 • Thành Đổ Nát" + "Di vật: 0 | Chiến thuật: Giữ Hàng Sau / Đánh Hàng Sau") and 2 small pixel pills below ("0 Shards", "0 Vàng").
- Top-Center: 1 brass pixel banner ("TURN 1 – XẾP ĐỘI HÌNH") above an 8-slot horizontal pixel Speed Queue (8 small pixel portraits with speed numbers 16, 15, 15, 14, 13, 13, 12, 11).
- Top-Right: Exactly 4 compact pixel buttons ("4x", "Bước", "Skip", and Gear Settings icon).
- Bottom-Left: Exactly 5 uniform Hero Portrait Cards ("Arthur", "Roy", "Kalvin", "Celine", "Rumy") with crisp pixel-art portraits, segmented pixel green HP & gold Energy bars, and exact numbers.
- Bottom-Right: Command deck with active hero bar ("Arthur • ATK 28 • DEF 26 • SPD 11 • E:0/100" + "Chiến thuật" button), exactly 3 pixel skill icons ("Shield Strike E:0", "Protect Ally E:0", "Bastion Shield E:20") with 2 "AUTO" pixel pills above the 2nd & 3rd skills, and 1 prominent hammered-gold pixel "BẮT ĐẦU [SPACE]" button with a crimson wax seal.
```

## 11. `11_ActiveBattle_F3_AIDebug.png` — Battle HUD + Bảng Phân Tích AI [F3]
```text
Redesign the uploaded Active Battle + F3 AI Debug screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut wood #1E1814, hammered antique brass borders #D49B42 with corner rivets, aged parchment accents #EAD8B1, crisp pixel font, NO smooth vector UI or smooth anime portraits).
STRICT LAYOUT LOCK: Apply the exact Concept 1 Battle HUD restyle from Image 10 (Top-Left plaque + 2 resource pills, Top-Center TURN 1 + 8-slot Speed Queue, Top-Right 4 buttons, Bottom-Left 5 pixel hero cards, Bottom-Right 3-skill deck + "BẮT ĐẦU [SPACE]", center pixel arena), AND restyle the right-side floating F3 panel ("PHÂN TÍCH AI CHIẾN THUẬT [F3]") into a cohesive walnut, brass & aged-parchment pixel drawer while preserving ALL its controls:
- Panel Header: "PHÂN TÍCH AI CHIẾN THUẬT [F3]" and exactly 2 pixel toggle buttons ("Theo lượt: BẬT" and "Đóng [F3]").
- Squad Tactical Summary lines + "CHỌN ĐƠN VỊ ĐỂ XEM PHÂN TÍCH AI".
- Unit Selector Grid: Row "Quân Ta:" with exactly 5 pixel buttons ("Arthur", "Roy" highlighted, "Kalvin", "Celine", "Rumy"); Row "Quân Địch:" with exactly 3 pixel buttons ("Orc Raider", "Goblin Crossbow", "Goblin Shaman").
- Selected Unit breakdown text and recessed parchment/dark walnut decision-log box below. Do NOT remove any button or overlap the Bottom-Right command deck.
```

## 12. `12_BossBattle_TheWarden.png` — Trận Đấu Boss (The Warden)
```text
Redesign the UI chrome, Boss Health Bar, portraits, and skill icons of the uploaded Boss Battle screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut wood #1E1814, hammered antique brass borders #D49B42 with corner rivets, aged parchment #EAD8B1, crimson wax seal #B82E2E, crisp pixel typography, NO smooth vector UI or smooth anime portraits).
STRICT LAYOUT LOCK: Keep the mossy ancient lab ruins pixel arena (~75% center), the 5 chibi heroes on the cyan 3×3 grid, and "[BOSS] The Warden (770/770)", "Orc Raider (317/317)", "Blight Lich (269/269)" on the crimson 3×3 grid, and preserve the EXACT HUD objects:
- Top-Left: Walnut & brass pixel plaque ("BOSS | Tầng 5 • Thánh Tích Độc Sương" + "Hiệu ứng: Mưa Axit | Di vật: 0 | Chiến thuật: Giữ Hàng Sau / Đánh Hàng Sau") + 2 pills ("0 Shards", "0 Vàng").
- Top-Center: Brass pixel banner "TURN 1 – XẾP ĐỘI HÌNH", directly above the prominent riveted crimson-and-brass pixel BOSS HP BAR ("The Warden | PHASE 1 (770/770)" with Boss pixel portrait icon on left), directly above the 8-slot pixel Speed Queue.
- Top-Right: Exactly 4 pixel buttons ("4x", "Bước", "Skip", Gear).
- Bottom-Left: Exactly 5 pixel-art Hero Portrait Cards ("Arthur", "Roy", "Kalvin", "Celine", "Rumy").
- Bottom-Right: Command deck with 3 pixel skills, 2 "AUTO" pills, "Chiến thuật" button, and wax-sealed hammered-gold "BẮT ĐẦU [SPACE]" button.
```

## 13. `13_BattleVictoryModal.png` — Bảng Thắng Trận
```text
Redesign the uploaded Battle Victory Modal screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut wood #1E1814, hammered antique brass borders #D49B42 with corner rivets, aged parchment #EAD8B1, crimson wax seals, crisp pixel font, NO smooth vector UI or smooth anime portraits).
STRICT LAYOUT LOCK: Keep the pixel battlefield and full Concept 1 Battle HUD behind (with Top-Center banner reading "CHIẾN THẮNG!" and Bottom-Right button reading "TIẾP TỤC [SPACE]"), and restyle the central floating Victory Modal preserving its EXACT elements:
- Modal Window: Riveted dark walnut & hammered brass pixel plaque in the upper-center arena.
- Title: "CHIẾN THẮNG TRẬN ĐẤU!" in crisp gold pixel font.
- Reward Summary Row: "+30" with pixel crystal shard icon and "+60" with pixel gold coin icon.
- Heal Line: "Toàn đội hình hồi +12% HP".
- Exactly 1 wide hammered-gold pixel CTA button: "CHIẾN THẮNG! NHẬN THƯỞNG ->". Do NOT add extra buttons or cards.
```

## 14. `14_PostBattleReward.png` — Chọn Phần Thưởng Di Vật
```text
Redesign the uploaded Post-Battle Reward screen screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut wood #1E1814, hammered antique brass borders #D49B42 with corner rivets, aged parchment accents #EAD8B1, crimson wax-seal ribbon details, crisp pixel font, NO smooth vector UI).
STRICT LAYOUT LOCK: Preserve the exact centered modal layout, exact card count, tray, and buttons:
- Modal Header: Title "CHỌN PHẦN THƯỞNG" and top-right gold pixel pill "Vàng: 60".
- Center Card Row: Exactly 3 vertical Relic Reward Cards side-by-side in riveted pixel silver frames ("DI VẬT BẠC: Vampiric Fang", "DI VẬT BẠC: Emergency Protocol", "DI VẬT BẠC: Battlefield Rhythm"), each containing its pixel relic icon inside a steel pixel socket, Vietnamese effect description, and 1 hammered-gold pixel button "NHẬN DI VẬT".
- Lower Owned Relics Box: Recessed dark walnut/parchment strip labeled "Di vật hiện có: Chưa thu thập".
- Bottom Footer: Exactly 1 centered hammered-brass pixel button "ĐỔI THƯỞNG (MIỄN PHÍ 1/1)". Do NOT change card count or button count.
```

## 15. `15_RelicShop.png` — Cửa Hàng Di Vật & Tiếp Tế
```text
Redesign the uploaded Relic Shop screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: warm pixel medieval tavern counter, dark walnut wood #1E1814, hammered antique brass borders #D49B42 with corner rivets, aged parchment #EAD8B1, crisp pixel font, NO smooth vector UI or smooth portraits).
STRICT LAYOUT LOCK: Preserve every shelf, card, NPC, portrait row, and button in its exact position:
- Top Bar: Gold pill "250 Vàng", Shop Info box ("Cấp Shop: Lv.0 • Boss đã hạ: 0 | Tỉ lệ ra đồ: Bạc 100% • Vàng 0% • Kim Cương 0%"), center title "CỬA HÀNG", top-right gold pixel button "TIẾP TỤC".
- Shelf 1 ("KỆ 1 • DI VẬT & MẢNH CHỈ SỐ [Còn 1 lượt mua]"): Exactly 3 silver-framed pixel cards ("Celine +2 SPD" with "MUA • 55 VÀNG", "Vampiric Fang" with "MUA • 95 VÀNG", "Hunter's Quiver" with "MUA • 95 VÀNG") plus 1 teal-emerald riveted pixel button on the right ("ĐỔI HÀNG 25 VÀNG").
- Right Side Merchant: Restyle the shopkeeper NPC into a warm 32-bit pixel-art merchant behind the wooden bar with an aged-parchment pixel speech bubble ("Chào chiến hữu! Bấm vào món muốn mua rồi bấm 'Tiếp tục' khi sẵn sàng.").
- Shelf 2 ("KỆ 2 • TIẾP TẾ Y TẾ CỐ ĐỊNH [Còn 1 lượt mua] • Không đổi khi Roll"): Exactly 2 amethyst/purple-rimmed pixel cards ("Thuốc Hồi Phục Chiến Đoàn" with "CHƯA CẦN DÙNG • 50V", "Chén Hồi Sinh Phượng Hoàng" with "CHƯA CẦN DÙNG • 90V").
- Bottom-Right Panel ("TÌNH TRẠNG ĐỘI HÌNH"): Exactly 5 hero HP rows ("Arthur", "Roy", "Kalvin", "Celine", "Rumy") with crisp pixel-art mini portraits and segmented pixel HP bars.
```

## 16. `16_BattleDefeatModal.png` — Bảng Thất Bại
```text
Redesign the uploaded Battle Defeat Modal screenshot into 100% authentic 32-bit tactical pixel art ("Chronicle of Iron & Parchment" style: dark walnut wood #1E1814, hammered antique brass borders #D49B42 with corner rivets, aged parchment #EAD8B1, crimson wax seal #B82E2E, crisp pixel typography, NO smooth vector UI or smooth anime portraits).
STRICT LAYOUT LOCK: Keep the pixel battlefield and full Concept 1 Battle HUD behind (showing empty cyan 3×3 ally grid, 3 surviving enemies on crimson 3×3 grid, 5 darkened 0-HP pixel hero portrait cards at bottom-left, Top-Center banner "THẤT BẠI", Bottom-Right "TIẾP TỤC [SPACE]"), and restyle the central floating Defeat Modal preserving its EXACT elements:
- Modal Window: Weathered dark walnut & iron-brass riveted pixel plaque in the upper-center arena.
- Title: "THẤT BẠI – ĐỘI HÌNH GỤC NGÃ" in crisp crimson pixel font.
- Button: Exactly 1 wide crimson pixel CTA button reading "KẾT THÚC TRÒ CHƠI". Do NOT add extra buttons or resurrect units.
```
