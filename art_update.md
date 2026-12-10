# Đề Xuất Nâng Cấp Toàn Diện UI/UX & Art Direction — *The Crownless Warband* (Pixel 2D Edition)

> **Vai trò thực hiện:** Game UI/UX Designer & 2D Art Director  
> **Phạm vi:** Toàn bộ hệ thống giao diện (`MainMenuAndSettingsView`, `WarbandHubView`, `FormationPrepView`, `MetaSkillTreeModalView`, `CampaignWorldMapView`, `BattleHudView`, `BattleModalsView`, `AIDebugOverlayUI`)  
> **Công cụ tạo Demo:** Google Flow — Project `art_update` (`Nano Banana 3`, `16:9`, `2K`)  
> **Tài nguyên ảnh đính kèm:** Thư mục [`ArtUpdate/`](ArtUpdate/)

---

## 1. Đánh Giá Hiện Trạng UI/UX & Art Hệ Thống Hiện Tại

Qua kiểm tra trực tiếp mã nguồn `Assets/_Project/Scripts/Presentation/UI/` (`UguiThemeFactory.cs`, `BattleHudView.cs`, `CampaignWorldMapView.cs`, `WarbandHubView.cs`, `FormationPrepView.cs`, `MetaSkillTreeModalView.cs`, `BattleModalsView.cs`, `MainMenuAndSettingsView.cs`) và các ảnh chụp build hiện hành (`Screenshots/polish_*.png`, `Screenshots/verify_*.png`), hệ thống hiện tại đã có **nền tảng UX chiến thuật rất tốt**, nhưng đang gặp **xung đột phong cách thị giác (Visual Style Clash)** giữa thế giới 2D Pixel Art và lớp UI bán-vector:

### 1.1. Những điểm mạnh cần giữ vững
- **Triết lý *"Strategy over Micromanagement"*:** Trung tâm màn hình chiến đấu mở rộng (>75% diện tích) cho cặp lưới $3 \times 3$ đối mặt; bảng `F3 Explainable AI` và `F8 Debug` tách biệt sạch sẽ.
- **Phân cấp thao tác & màu nút nhất quán:** `UguiThemeFactory.HarmonizeButtonColor` đã gom nút bấm về 3 nhóm ngữ nghĩa rõ ràng (Vàng Đồng CTA, Nâu Đồng điều hướng, Đỏ Rượu cảnh báo) và phân tách bậc hiếm Di vật (`Silver`, `Gold`, `Diamond`, `SupplyPurple`).
- **Tích hợp tốt luồng Campaign:** `WarbandHubView` $\rightarrow$ `FormationPrepView` $\rightarrow$ `CampaignWorldMapView` (Tilemap `26x14`) $\rightarrow$ `BattleHudView` $\rightarrow$ `BattleModalsView` (Shop/Reward) chạy liền mạch.

### 1.2. Bốn điểm nghẽn Art & UX cần lột xác sang Pixel 2D thuần nhất
1. **Lệch ngôn ngữ đồ họa (Pixel World vs. Smooth Vector UI):** Nhân vật chibi, tilemap bản đồ và sàn đấu đang mang chất **Pixel Art**, nhưng khung panel (`_roundedPanelSprite`), font `Tektur-Bold` render mượt (`GlyphRenderMode.SDFAA`), tranh Key Art Main Menu và chân dung `Portrait_Player_*.png` lại mang nét vẽ anime/vector trơn mịn. Điều này làm lớp HUD trông như "đặt đè lên" thay vì thuộc về cùng một thế giới game.
2. **Viền khung & Nút bấm thiếu chất liệu Pixel Bevel:** Các khung và nút hiện dùng góc bo tròn mềm (`Bilinear` mượt) thay vì **9-slice Pixel Bevel** (viền ngoài `1–2px` tối sẫm, cạnh sáng trên/trái, bóng đổ dưới/phải, đinh tán/hoa văn góc pixel sắc cạnh).
3. **Chân dung Hero & Icon Kỹ năng chưa đồng bộ pixel:** Ở góc dưới trái Battle HUD, chân dung anime nét mảnh khi thu nhỏ mất đi sự gắn kết với sprite chibi pixel đang đứng trên lưới $3 \times 3$.
4. **Độ nổi bật của Node trên Bản đồ (`CampaignWorldMapView`):** Trên nền cỏ sáng của bản đồ thế giới (`verify_map1.png`), các node đã mờ hoặc chưa mở dễ bị chìm, nhãn tên node hơi nhỏ và thiếu khung cờ/đá pixel có độ tương phản cao.

---

## 2. Ba Phương Án Đề Xuất Toàn Diện (Pixel 2D UI/UX Demos)

Cả 3 phương án đều tuân thủ nguyên tắc **100% Pixel-Art Chrome đồng bộ với nhân vật & chiến trường**, giữ nguyên toàn bộ mapping dữ liệu từ `BattleState` / `RunState` và bố cục neo `1920x1080` của GDD.

---

### Phương Án 1: **Chronicle of Iron & Parchment** *(Biên Niên Sử Sắt & Da Thuộc)*
> **Cảm hứng:** *Octopath Traveler*, *Tactics Ogre: Reborn*, *Wargroove*  
> **Định hướng:** Nâng cấp trực tiếp bảng màu **Gỗ Óc Chó & Đồng Cổ** hiện có của `UguiThemeFactory.cs` lên chuẩn **32-bit Hand-Pixelled Tactical UI**, tạo cảm giác chiến trường trung cổ ấm áp, chắc tay và cổ điển.

#### Demo Trực Quan
**A. Màn hình Chiến đấu (Battle HUD):**
![Concept 1 Battle HUD](ArtUpdate/concept1_battle_hud.png)

**B. Hệ thống Toàn bộ Giao diện (Main Menu • Warband Hub & Formation • Campaign Map • Relic Shop & Rewards):**
![Concept 1 Full UI Suite](ArtUpdate/concept1_full_ui_suite.png)

#### Đặc tả Art & Color Tokens
| Thành phần | Mã màu / Chất liệu đề xuất | Ghi chú Pixel Art |
|---|---|---|
| **Nền Panel Chính** | Gỗ óc chó tối `#1E1814` & `#2B231D` (vân gỗ pixel subtle 2–3%) | Không bo tròn mềm; dùng góc khuyết bậc pixel `3px` |
| **Viền & Đinh tán** | Đồng cổ dập `#D49B42` (highlight `#F5CF7B`, shadow `#6E4E24`) | 4 góc gắn đinh tán pixel `4x4`, viền ngoài đen `#0B0908` |
| **Nền Thẻ / Bản đồ** | Da thuộc cổ `#EAD8B1` / Nâu đất `#3A2F26` | Dùng cho bảng đội hình $3 \times 3$, danh sách mô tả & biển tên |
| **Điểm nhấn (Accent)** | Sáp niêm phong đỏ `#B82E2E` & Vàng mật ong `#E3AD5B` | Nút `START` có dấu sáp niêm phong đỏ nổi bật |
| **Typography** | Pixel Serif/Display sắc cạnh (viền đen `1px` + drop shadow `1px`) | Chuyển từ `SDFAA` trơn sang Pixel Bitmap / `Point` crisp |

#### Điểm nhấn UX trên từng màn hình
- **Main Menu:** Logo *The Crownless Warband* chế tác dạng huy hiệu vương miện vỡ bằng đồng pixel; 4 nút gỗ đóng đinh tán gọn bên dưới, giữ trọn cảnh hoàng hôn thành đổ nát với 5 anh hùng đối diện Boss Minotaur.
- **Warband Hub & Formation:** Danh sách 5 tướng bên trái hiện rõ HP/MP/ATK/DEF dạng thanh pixel phân đốt; bên phải là bàn sa bàn da thuộc $3 \times 3$ có mũi tên chỉ hướng tuyến `Trước / Giữa / Sau`.
- **Campaign Map:** Bản đồ giấy da thuộc đóng khung gỗ-đồng với lộ trình đá phân nhánh rõ ràng, các node (`Combat`, `Elite`, `Treasure`, `Shop`, `Boss`) gắn thẻ da thuộc viền đồng đọc cực rõ; thanh HP 5 tướng neo gọn ở đáy.
- **Battle HUD & Shop:** Khung chân dung 5 tướng dùng **pixel portrait** đồng bộ với sprite trên sân; nút `AUTO` chuyển thành thẻ lục giác xanh rêu dễ nhận biết; cửa hàng thiết kế thành quầy rượu trung cổ ấm cúng, thẻ Di vật Silver / Hammered Gold / Faceted Diamond có dải ruy-băng sáp đỏ ở góc.

#### Đánh giá
- **Ưu điểm:** Kế thừa 100% định hướng màu sắc Gỗ Óc Chó & Đồng Cổ đã xây dựng trong `UguiThemeFactory.cs`; ấm áp, thân thiện, chuyển đổi tài nguyên ít rủi ro nhất.
- **Nhược điểm:** Độ tương phản ở biome tối như `LabComplex` hoặc `IndustrialZone` có thể hơi trầm nếu không giữ viền đồng sáng `#F5CF7B`.

---

### Phương Án 2: **Obsidian Citadel & Runestone** *(Thành Trì Hắc Diện Thạch & Cổ Ngữ)*
> **Cảm hứng:** *Sea of Stars*, *Loop Hero*, *Darkest Dungeon* (Pixel Edition)  
> **Định hướng:** **Dark Tactical Arcane Pixel Art** — dùng đá Hắc Diện Thạch đẽo gọt, khung thép xám nòng súng và các đường khắc cổ ngữ phát sáng (`Cyan` cho phe Player, `Amber/Gold` cho Lượt & CTA, `Crimson` cho Enemy).

#### Demo Trực Quan
**A. Màn hình Chiến đấu (Battle HUD):**
![Concept 2 Battle HUD](ArtUpdate/concept2_battle_hud.png)

**B. Hệ thống Toàn bộ Giao diện (Main Menu • Warband Hub & Skill Tree • Campaign Map • Relic Shop & Rewards):**
![Concept 2 Full UI Suite](ArtUpdate/concept2_full_ui_suite.png)

#### Đặc tả Art & Color Tokens
| Thành phần | Mã màu / Chất liệu đề xuất | Ghi chú Pixel Art |
|---|---|---|
| **Nền Panel Chính** | Đá Hắc Diện Thạch `#11151E` & `#252C3B` | Bề mặt đá xám xanh lạnh tách bạch hoàn toàn khỏi nền cát/gạch vàng của sân đấu |
| **Viền & Khung Thép** | Thép rèn `#6C7A96` (highlight `#A7B8D9`, dark `#090B10`) | Góc vát chéo kiểu kiến trúc pháo đài cổ (`Chamfered Pixel Corner`) |
| **Điểm nhấn Phe Player** | Cổ ngữ Cyan `#33D6FF` | Khắc rune ở 4 góc thẻ tướng đang chọn, ổ kỹ năng và đường nối Skill Tree |
| **Điểm nhấn CTA / Turn** | Vàng Hổ Phách Rèn `#F2A93B` | Dùng cho nút `START`, chỉ số Vàng và các nhánh Skill nâng cấp tối đa |
| **Typography** | Geometric Pixel Sans-Serif sắc lẹm, khoảng cách thoáng | Đọc cực tốt các thông số nhỏ (`HP`, `EN`, `SPD`, `F3 AI Score`) |

#### Điểm nhấn UX trên từng màn hình
- **Main Menu:** Logo đá khắc phát sáng cổ ngữ Cyan trên nền thành trì u ám; cụm nút thép rèn nổi bật rõ trạng thái Hover (viền sáng Cyan).
- **Warband Hub & Skill Tree:** Tích hợp tab chuyển nhanh (`ROSTER | SKILL TREE | FORMATION | FORGE`), bảng **Skill Tree** cột song song với các đường nối phát sáng Cyan/Vàng cực kỳ ăn khớp với hệ thống `MetaSkillTreeModalView` 80 cấp hiện tại.
- **Campaign Map:** Bản đồ chiến dịch dùng các trụ đá cổ ngữ (`Runestone Markers`) phát sáng phân cấp rõ Node thường / Elite / Boss đầu lâu lửa; thanh trạng thái trên cùng gọn và sắc nét.
- **Battle HUD & Shop:** Đây là phương án có **độ tương phản HUD-vs-Arena cao nhất** — cụm HUD đá tối giúp sân đấu sáng ở giữa bật lên rực rỡ; ô kỹ năng hình thoi/vuông vát góc phát sáng tạo cảm giác chiến thuật hiện đại, đồng thời hợp nhất hoàn hảo với bảng phân tích `F3 Explainable AI`.

#### Đánh giá
- **Ưu điểm:** Rất hợp với tinh thần *"Dark Tactical Fantasy / Gritty Warband"* trong `visual-polish-2d`; cân tốt cả 3 Biome (`RuinedCity`, `IndustrialZone`, `LabComplex`) và đặc biệt tôn lên chất lượng của cây kỹ năng Meta & F3 AI.
- **Nhược điểm:** Cần viết lại bảng token màu chủ đạo trong `UguiThemeFactory.cs` từ tông nâu ấm sang tông đá lạnh (`Obsidian Slate`).

---

### Phương Án 3: **Royal Banner & Golden Tapestry** *(Hoàng Kỳ & Thảm Vàng Chiến Thuật)*
> **Cảm hứng:** *Fire Emblem (GBA / HD-2D)*, *Triangle Strategy*, *Final Fantasy Tactics*  
> **Định hướng:** **Classic 16-bit/32-bit Tactical JRPG Pixel Art** — sử dụng nền xanh dương hoàng gia thẫm (*Midnight Navy*), viền hoa văn chỉ vàng tinh xảo, dải ruy-băng cờ đuôi én và nút bấm nổi khối 2 nấc kinh điển.

#### Demo Trực Quan
**A. Màn hình Chiến đấu (Battle HUD):**
![Concept 3 Battle HUD](ArtUpdate/concept3_battle_hud.jpg)

**B. Hệ thống Toàn bộ Giao diện (Main Menu • Warband Formation • Campaign Map • Relic Shop & Rewards):**
![Concept 3 Full UI Suite](ArtUpdate/concept3_full_ui_suite.png)

#### Đặc tả Art & Color Tokens
| Thành phần | Mã màu / Chất liệu đề xuất | Ghi chú Pixel Art |
|---|---|---|
| **Nền Panel Chính** | Xanh Hoàng Gia Thẫm `#141B2D` & `#1F2B47` | Tạo cảm giác sạch sẽ, trang trọng, đúng chất RPG chiến thuật theo lượt |
| **Viền & Hoa văn** | Vàng Hoàng Kim `#F0B93B` + viền trong Kem Ngà `#FAF3E0` | Hoa văn góc filigree pixel mảnh tạo vẻ sang trọng như sách sử |
| **Header / Banner** | Cờ đuôi én (*Swallowtail Ribbon*) xanh-vàng | Dùng cho `FLOOR 1 - RUINED CITY`, `TURN 1`, tiêu đề Chapter bản đồ |
| **Nút bấm & Thanh HP** | Bevel 2 nấc kinh điển, HP Xanh Ngọc `#2ECC71`, CTA Vàng `#F0B93B` | Trạng thái nhấn/hover rõ ràng bằng viền sáng kem |
| **Typography** | Pixel JRPG truyền thống bóng đổ `1px` đen tuyền | Dễ đọc từ xa trên màn hình thuyết trình/projector |

#### Điểm nhấn UX trên từng màn hình
- **Main Menu:** Huy hiệu đôi cánh vàng rực rỡ; nút chọn kèm con trỏ thanh kiếm pixel kinh điển (rất quen thuộc với game thủ Tactical RPG).
- **Warband Formation:** Bảng xếp đội hình $3 \times 3$ đánh dấu rõ từng hàng `FRONT / MID / BACK` kèm tổng lực chiến và bộ lọc vai trò, cực dễ hiểu cho người chơi mới.
- **Campaign Map:** Bản đồ thế giới tươi sáng, đường lát gạch đá rõ mạch lạc; mỗi Node là một tấm khiên cờ hiệu đỏ/tím/vàng tách biệt hẳn khỏi thảm cỏ xanh.
- **Battle HUD & Shop:** Bố cục thẻ tướng ở đáy cực kỳ gọn gàng, khoảng thở giữa các nút rộng rãi; cửa hàng Hậu cần (*Quartermaster's Relic Shop*) sáng sủa, dễ nhìn thấy ngay giá vàng và số sao bậc hiếm của Di vật.

#### Đánh giá
- **Ưu điểm:** Tính nhận diện dòng game **Tactical RPG** cao nhất, rất sáng sủa và dễ đọc khi trình diễn/bảo vệ đồ án; không bị tối mắt.
- **Nhược điểm:** Tông Xanh Hoàng Gia hơi mang sắc thái "anh hùng ca cổ điển" hơn là "u ám/gritty" nếu bước sang tầng `LabComplex` hoặc `IndustrialZone`.

---

## 3. Ma Trận So Sánh & Khuyến Nghị Lựa Chọn

| Tiêu chí đánh giá | Concept 1: Iron & Parchment | Concept 2: Obsidian & Runestone | Concept 3: Royal Banner & Gold |
|---|---|---|---|
| **Độ khớp với Sprite Chibi & Tilemap hiện tại** | ⭐⭐⭐⭐⭐ (Tuyệt đối) | ⭐⭐⭐⭐⭐ (Tuyệt đối) | ⭐⭐⭐⭐⭐ (Tuyệt đối) |
| **Độ tương phản HUD vs. Chiến trường sáng** | ⭐⭐⭐⭐ | ⭐⭐⭐⭐⭐ (Tốt nhất) | ⭐⭐⭐⭐ |
| **Hợp với 3 Biomes (`Ruins`, `Industrial`, `Lab`)** | ⭐⭐⭐⭐ (Rất hợp Ruins/Shop) | ⭐⭐⭐⭐⭐ (Cân mọi Biome + Boss) | ⭐⭐⭐ (Hơi sáng với Lab) |
| **Hợp với hệ thống Skill Tree & F3 AI Debug** | ⭐⭐⭐⭐ | ⭐⭐⭐⭐⭐ (Ăn ý nhất) | ⭐⭐⭐⭐ |
| **Độ dễ chuyển đổi từ `UguiThemeFactory.cs` gốc** | ⭐⭐⭐⭐⭐ (Giữ nguyên hệ màu Walnut/Gold) | ⭐⭐⭐ (Đổi sang Slate/Cyan) | ⭐⭐⭐ (Đổi sang Navy/Gold) |
| **Ấn tượng thị giác khi trình diễn sản phẩm** | Ấm áp, thủ công, đậm chất indie | Hiện đại, ngầu, sắc bén, high-contrast | Trang trọng, chuẩn mực JRPG kinh điển |

### Khuyến nghị từ Art Director:
- **Chọn Concept 1 (*Chronicle of Iron & Parchment*)** nếu bạn muốn **giữ nguyên bản sắc Gỗ Óc Chó & Đồng Cổ** đã thống nhất trong codebase hiện tại, nâng cấp triệt để độ sắc nét pixel art với chi phí tái cấu trúc thấp nhất.
- **Chọn Concept 2 (*Obsidian Citadel & Runestone*)** nếu bạn muốn **tối đa độ tương phản & đẳng cấp Dark Tactical Fantasy**, làm nổi bật cực mạnh các hiệu ứng phép thuật, Boss *The Warden*, cây kỹ năng Meta và chế độ `F3 AI Debug`.
- **Chọn Concept 3 (*Royal Banner & Golden Tapestry*)** nếu bạn muốn hướng game về **phong cách Tactical JRPG cổ điển sáng sủa, sang trọng** và dễ đọc nhất trên máy chiếu/màn hình rộng.

---

## 4. Lộ Trình Chuyển Đổi Kỹ Thuật Sang Pixel UI (Sau Khi Bạn Chốt Concept)

Để giữ đúng **Flash Coding Protocol** (không chạm `CrownlessWarband.Core`, mỗi bước $\le 3$ script, giữ Zero-GC):

1. **Chuẩn hóa Pipeline Pixel Sprite (`Assets/_Project/Resources/UI/Theme/`):**
   - Tạo bộ **9-slice Pixel Frame** (`PanelFrame`, `ButtonNormal`, `ButtonHover`, `ButtonCTA`, `CardSilver/Gold/Diamond`, `SkillSocket`, `HeaderBanner`) ở kích thước gốc nhỏ (`32x32` hoặc `48x48` px, `border` 9-slice `8–12px`), thiết lập `FilterMode.Point`, `TextureCompression.Uncompressed` để không bao giờ bị nhòe viền pixel ở `1920x1080`.
2. **Chuyển Portrait & Icon sang Pixel Art đồng bộ:**
   - Thay 5 `Portrait_Player_*.png` và Enemy portraits sang chân dung pixel `48x48` / `64x64` (`FilterMode.Point`) khớp với tạo hình chibi trên sân $3 \times 3$.
3. **Nâng cấp Pixel Font trong `UguiThemeFactory.cs`:**
   - Thay `GlyphRenderMode.SDFAA` mịn bằng font Pixel (hỗ trợ đầy đủ tiếng Việt có dấu như *Silver*, *VT323*, *Pixelify Sans*, *Terminus* hoặc `Raster` crisp) với viền `1px` sắc nét.
4. **Cập nhật theo từng đợt nhỏ ($\le 3$ file/đợt):**
   - *Đợt 1:* `UguiThemeFactory.cs` + `UiIconCatalog.cs` (Color tokens, 9-slice sprites, Pixel Font).
   - *Đợt 2:* `BattleHudView.cs` + `FormationPrepView.cs` (Battle HUD & $3 \times 3$ Grid Chrome).
   - *Đợt 3:* `MainMenuAndSettingsView.cs` + `WarbandHubView.cs` + `MetaSkillTreeModalView.cs`.
   - *Đợt 4:* `CampaignWorldMapView.cs` + `MapNodeMarkerView.cs` + `BattleModalsView.cs` + `AIDebugOverlayUI.cs`.
