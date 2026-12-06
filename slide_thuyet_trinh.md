# BỘ SLIDE THUYẾT TRÌNH BÁO CÁO ĐỒ ÁN MÔN HỌC
**Môn học:** Công Nghệ Mới và Phát Triển Ứng Dụng trong CNTT  
**Đề tài:** DUAL TACTICS – CLASH OF ERAS (Hệ Thống Game Chiến Thuật Thích Ứng 3D & Sa Bàn AR Tabletop Tích Hợp Mạng Nơ-ron Deep Learning, Xác Thực Đám Mây Đa Thiết Bị và Điện Toán Đám Mây Lai)  
**Hướng dẫn định dạng cho AI Slide Agent:** Tạo đúng 20 slides theo phân tách `---`. Sử dụng tông màu tối hiện đại (Dark Tech / Slate) kết hợp màu nhấn hổ phách (Amber) và xanh ngọc (Cyan). Giữ nội dung trên slide súc tích, trình bày bảng biểu rõ ràng, chừa khung hình ảnh cho các slide có ghi chú `Hình minh họa`, và đưa phần `Speaker Notes` vào ghi chú thuyết trình.

---

## SLIDE 1: TRANG TIÊU ĐỀ (TITLE SLIDE)
* **Layout gợi ý:** Trang bìa chính giữa, nền tối công nghệ kèm điểm nhấn hổ phách/cyan.
* **Hình ảnh minh họa:** Logo Đại học Công nghiệp TP.HCM (IUH) + Ảnh tổng quan chiến trường 3D.
* **Nội dung trình chiếu:**
  * **Đề tài:** DUAL TACTICS: CLASH OF ERAS
  * **Tiêu đề phụ:** Game Chiến Thuật Thích Ứng 3D & Sa Bàn AR Tabletop Tích Hợp Deep Learning, Xác Thực Đám Mây Đa Thiết Bị và Hybrid Cloud
  * **Môn học:** Công Nghệ Mới và Phát Triển Ứng Dụng trong CNTT
  * **Giảng viên hướng dẫn:** TS. Đặng Thị Phúc – ThS. Nguyễn Ngọc Lễ
  * **Nhóm thực hiện:**
    * Mai Vân Long – MSSV: `23730631` *(Nhóm trưởng)*
    * Đặng Thanh May – MSSV: `23720441`
    * Nguyễn Phan Anh Khoa – MSSV: `23696801`
* **Người trình bày:** Mai Vân Long
> **Speaker Notes:** Kính chào Quý Thầy Cô và các bạn. Hôm nay nhóm chúng em gồm 3 thành viên xin phép trình bày đồ án môn Công nghệ mới với đề tài Dual Tactics: Clash of Eras – hệ thống game chiến thuật thích ứng 3D kết hợp Sa bàn AR, mạng nơ-ron Deep Learning và điện toán đám mây lai.

---

## SLIDE 2: ĐẶT VẤN ĐỀ & 9 MỤC TIÊU ĐỘT PHÁ
* **Layout gợi ý:** Chia 2 cột (Trái: Hạn chế game truyền thống | Phải: 9 Mục tiêu & Công nghệ mới).
* **Hình ảnh minh họa:** Sơ đồ kết nối 5 trụ cột công nghệ (Unity 6 URP, Threat-Aware $A^*$, Deep Learning, AR Tabletop, Hybrid Cloud).
* **Nội dung trình chiếu:**
  * **Hạn chế Tower Defense truyền thống:**
    * Kịch bản tấn công tĩnh (*Scripted Waves*), dễ đoán, giảm giá trị chơi lại.
    * Quái vật di chuyển tuyến tính, không nhận biết vùng nguy hiểm hay hỏa lực tháp.
  * **9 Mục tiêu đột phá của đồ án:**
    1. **Dual Game Modes:** Chơi đối xứng Thủ Thành & Công Thành kèm Radar 2D.
    2. **Precomputed Threat-Aware $A^*$:** Tiền tính toán 3 lộ trình trong 5s chuẩn bị (`0ms` runtime), phân luồng chuẩn Cánh Trái / Cánh Phải / Đục Phá.
    3. **Siege Breaker AI & Cân bằng đội hình:** Chuyên biệt hóa Ankylosaurus (`390 dmg/hit`, `5.2x`), giảm 40% mật độ đợt quái đi kèm tăng tốc & né đòn Velociraptor (`28%`), tăng tốc T-Rex (`5.2f`).
    4. **PrehistoricTacticsNet (`16→32→16→4/4/1`):** Mạng nơ-ron đa nhiệm + đồ thị hội tụ 500 episodes dựng sẵn lúc khởi động & XAI Rationale chi tiết.
    5. **Full State Restoration & Cầu gỗ phá hủy:** Tự động loại bỏ mặt sàn tương ứng khi cầu gỗ sập và khôi phục trọn vẹn qua `ResetEntireVillage()` / `Wall.FullRestore()`.
    6. **AR Tabletop & Shadow Matte:** Sa bàn 6-DOF cắt cúp biên & đổ bóng thực tế lên mặt bàn.
    7. **Tài khoản Tù Trưởng, Save theo từng bản đồ & BXH SQL:** Cô lập tiến trình từng bản đồ và lọc trùng lặp BXH bằng SQL Window Function.
    8. **Hybrid Cloud Live:** Triển khai Railway PaaS 24/7 (Dashboard 8 đường Telemetry, Sandbox 11 tham số), Docker Container & đa nền tảng.
    9. **Kiến trúc 1 Build – 2 Chế độ (`PrehistoricDeveloperMode`):** Player Mode mặc định gọn sạch (AI chạy ngầm 100%) & Dev/XAI Mode (`F9` / Cài đặt) cho Giảng viên.
* **Người trình bày:** Mai Vân Long
> **Speaker Notes:** Để giải quyết tính đơn điệu của dòng game thủ thành truyền thống, nhóm em đã hiện thực hóa 9 mục tiêu kỹ thuật trọng tâm, kết hợp đồng bộ giữa đồ họa Unity 6 URP, AI nhận thức đe dọa, học sâu 16→32→16 On-Device/Cloud, kiến trúc 1 Build – 2 Chế độ, sa bàn AR và hạ tầng đám mây lai.

---

## SLIDE 3: KIẾN TRÚC HỆ THỐNG 3 TẦNG & LUỒNG DỮ LIỆU
* **Layout gợi ý:** Sơ đồ kiến trúc 3 tầng từ trái sang phải kèm hộp cơ chế Fallback.
* **Hình ảnh minh họa:** Biểu đồ kiến trúc 3 tầng (Client – Transport – Cloud Backend).
* **Nội dung trình chiếu:**
  * **Tầng 1 – Client (Unity 6000.6.4f1):** Gameplay Manager, Threat-Aware $A^*$, AR Tabletop Controller, On-Device C# Neural Net, UI/HUD.
  * **Tầng 2 – Transport Layer:** Giao thức HTTPS / RESTful JSON API (hoặc Docker LAN HTTP), tích hợp *Retry*, *Timeout* và *Circuit Breaker*.
  * **Tầng 3 – Cloud Backend (FastAPI trên Railway / Docker):** Suy luận PyTorch, Cloud Save/Load, Telemetry thời gian thực & Web Dashboard.
  * **Cơ chế Fallback Zero-Downtime:**
    * Ưu tiên nhận đối sách từ Cloud PyTorch.
    * Nếu mất mạng hoặc phản hồi $> 800\text{ms}$, tự động chuyển sang mô hình On-Device C# với độ trễ $< 0.05\text{ms}$.
* **Người trình bày:** Mai Vân Long
> **Speaker Notes:** Toàn bộ hệ thống được tổ chức theo kiến trúc phân tán 3 tầng chặt chẽ. Đặc biệt, cơ chế Fallback Zero-Downtime đảm bảo trò chơi vận hành mượt mà không bao giờ bị gián đoạn ngay cả khi mất kết nối Internet.

---

## SLIDE 4: HAI CHẾ ĐỘ CHƠI ĐỐI XỨNG & KHÔI PHỤC TRẠNG THÁI
* **Layout gợi ý:** Chia 2 cột so sánh 2 chế độ chơi + Khung kỹ thuật bên dưới.
* **Hình ảnh minh họa:** `Hình 1` (Chế độ Công Thành) & `Hình 2` (Chế độ Thủ Thành).
* **Nội dung trình chiếu:**
  * **Chế độ 1 – Thủ Thành Tiền Sử (Tower Defense):**
    * Quản lý Vàng, xây dựng 7 loại công trình phòng ngự & bẫy bảo vệ Căn Cứ Làng.
  * **Chế độ 2 – Công Thành Tiền Sử (Dino Assault):**
    * Đổi vai chỉ huy bầy khủng long tiêu diệt Căn Cứ Làng (`Base HP = 1000 + (Level - 1) * 350`).
    * Quản lý Thịt triệu hồi 4 loài: *Velociraptor, Pterodactyl, Ankylosaurus, T-Rex*.
  * **Full State Restoration & Lưu trữ độc lập theo bản đồ:**
    * `ResetEntireVillage()` và `Wall.FullRestore()` khôi phục 100% HP, Renderers, Colliders, NavMeshObstacles & mặt sàn cầu khi chơi lại hiệp mà **không cần reload Scene**.
    * Tự động gắn thanh máu nổi World-Space (`Unit.EnsureHealthBarAttached`) và tách riêng tiến trình qua `MapDefenseProfiles[3]` / `MapAssaultProfiles[3]`.
* **Người trình bày:** Mai Vân Long
> **Speaker Notes:** Người chơi có thể trải nghiệm cả hai vai trò phòng thủ và tấn công trên từng bản đồ độc lập. Khi chơi lại hiệp, cơ chế Full State Restoration phục hồi nguyên vẹn mọi công trình và mặt sàn mà không cần tải lại Scene.

---

## SLIDE 5: THUẬT TOÁN THREAT-AWARE $A^*$ & TIỀN TÍNH TOÁN 3 LỘ TRÌNH
* **Layout gợi ý:** Công thức toán học nổi bật + 3 thẻ lộ trình chiến thuật.
* **Hình ảnh minh họa:** `Hình 5` (Bản đồ nhiệt Deadliness Heatmap $64 \times 64$).
* **Nội dung trình chiếu:**
  * **Hàm chi phí bước đi nâng cao trên lưới $64 \times 64$ (4096 ô):**
    $$g(v) = g(u) + \text{dist}(u, v) \cdot \Big(1 + w_{\text{threat}} \cdot \text{ThreatScore}(v)\Big) + \text{WallPenalty}(v)$$
  * **Trọng số đặc thù từng loài:** Velociraptor bọc sườn ($w_{\text{threat}} = 4.5$), Ankylosaurus chịu đòn phá tường ($w_{\text{threat}} = 0.35$).
  * **Tiền tính toán 3 lộ trình trong 5s chuẩn bị (`0ms` Runtime Overhead, phân luồng theo camera `-Z`):**
    * 🔵 **Đường Xanh Lam (`+X`, `PositiveXWing` – `#1AEBFF`):** Bọc sườn cánh trái né cụm tháp nỏ.
    * 🟡 **Đường Vàng Sáng (`-X`, `NegativeXWing` – `#FFEB26`):** Bọc sườn cánh phải tiếp cận từ hành lang rìa.
    * 🟠 **Đường Cam Đỏ (`CenterCorridor` – `#FF731A`):** Đục phá trực diện dành cho Khủng Long Giáp & T-Rex; cô lập bảng màu giữa 2 chế độ qua `ApplyLineColors()`.
* **Người trình bày:** Mai Vân Long
> **Speaker Notes:** Thay vì gọi thuật toán A* liên tục ở 60Hz gây tụt FPS trong giao tranh, hệ thống tiền tính toán sẵn 3 lộ trình chiến thuật độc lập theo đúng góc nhìn camera, giúp chi phí tìm đường trong suốt trận đấu gần như bằng 0 ms và màu sắc luôn phân biệt rõ giữa Cánh Trái, Cánh Phải và Trung lộ.

---

## SLIDE 6: THỰC NGHIỆM THREAT-AWARE $A^*$ & DYNAMIC WAYPOINT
* **Layout gợi ý:** Bảng so sánh hiệu quả bên trái + Hình ảnh quỹ đạo bọc sườn bên phải.
* **Hình ảnh minh họa:** `Hình 6` (Quỹ đạo bọc sườn thông minh Dual-Flank của bầy Velociraptor).
* **Nội dung trình chiếu:**
  * **Dynamic Waypoint Progression (`InitializeOrAdvanceTacticalWaypoints`):**
    * Tự động lọc bỏ các waypoint phía sau lưng (`wpDistToBase <= myDistToBase + 3.0f`) để bám thẳng quỹ đạo tiến công mượt mà dọc theo Heatmap.
  * **Kết quả thực nghiệm đối chứng:**

| Tiêu chí đánh giá | $A^*$ Truyền thống | Threat-Aware $A^*$ | Cải thiện |
| :--- | :---: | :---: | :---: |
| **Tỷ lệ sống sót tiếp cận căn cứ** | 18% | **76%** | **+322%** |
| **Lượng máu trung bình còn lại** | 12.4% | **58.2%** | **+369%** |
| **Hành vi chiến thuật** | Đi thẳng vào làn đạn | Bọc sườn qua vùng xanh | Thích ứng thông minh |

* **Người trình bày:** Mai Vân Long
> **Speaker Notes:** Kết quả thực nghiệm cho thấy thuật toán Threat-Aware A* giúp tỷ lệ sống sót của bầy khủng long tiếp cận căn cứ tăng từ 18% lên 76%, tương đương mức cải thiện 322% so với A* truyền thống.

---

## SLIDE 7: MẠNG NƠ-RON ĐA NHIỆM PREHISTORICTACTICSNET
* **Layout gợi ý:** Sơ đồ luồng `16 Inputs -> 32 Hidden -> 16 Hidden -> 4/4/1 Heads`.
* **Hình ảnh minh họa:** Sơ đồ kiến trúc mạng nơ-ron `16 → 32 → 16 → 4/4/1` trong Unity XAI Monitor.
* **Nội dung trình chiếu:**
  * **Kiến trúc Multi-Task Neural Network (C# On-Device & Cloud PyTorch):**
    * **Input ($\mathbf{x} \in \mathbb{R}^{16}$):** Vàng, Máu căn cứ, Tiến trình Wave, 6 loại tháp & bẫy (Cung, Nỏ, Bắn Đá, Cột Sét, Hắc Ín/Băng, Bẫy Chông), Tường `(Clone)`, Tổng DPS, Kỹ năng DDA, Mật độ 3 khu vực (Trái/Phải/Trung tâm), Chỉ số mê cung.
    * **2 Tầng ẩn:** `32` nơ-ron (*LeakyReLU*) $\to$ `16` nơ-ron (*LeakyReLU*).
    * **Archetype Head (Softmax 4):** Tỷ lệ 4 loài khủng long khắc chế.
    * **Tactic Head (Softmax 4):** Chiến thuật (*Swarm Rush, Pincer Flank, Siege Breach, Aerial Decoy*).
    * **Value Head (Sigmoid 1):** Xác suất phá vỡ phòng tuyến $V(s) \in [0, 1]$ *(cộng tác Q-Learning chọn cổng & DDA `0.85x–1.35x`)*.
  * **Hàm mất mát:** $\mathcal{L}_{\text{total}} = \mathcal{L}_{\text{policy}} + 0.5\mathcal{L}_{\text{value}} + \lambda_{\text{KL}}\text{KL}(\text{Uniform}\|\pi)$ (`klCoeff = 0.14`, SGD clipping `[-5, 5]`).
* **Người trình bày:** Mai Vân Long
> **Speaker Notes:** Mạng nơ-ron PrehistoricTacticsNet tiếp nhận 16 đặc trưng cục diện trận đấu qua 2 tầng ẩn 32 và 16 nơ-ron để xuất ra đồng thời cơ cấu đội hình, chiến thuật tổng thể và hàm giá trị V(s), kết hợp Q-Learning chọn cổng đột kích và hệ số điều chỉnh độ khó động DDA.

---

## SLIDE 8: XAI MONITOR, 1 BUILD – 2 CHẾ ĐỘ & HUẤN LUYỆN 500 EPISODES
* **Layout gợi ý:** Chia 2 cột (Trái: Kiến trúc 1 Build – 2 Chế độ & Học kép | Phải: HUD XAI Monitor 6 phân hệ).
* **Hình ảnh minh họa:** `Hình 7` (XAI Monitor HUD phím `F1`) & `Hình 8` (Đồ thị hội tụ Loss & Reward + Sơ đồ nơ-ron).
* **Nội dung trình chiếu:**
  * **Kiến trúc Học kép (Dual Learning Architecture):**
    * **`FastForwardOfflineTrainer`:** Tự động dựng sẵn đường cong hội tụ **500 episodes** ngay lúc khởi động trên mạng cô lập `tempNet` (bảo toàn trọng số `pretrained_tactics_weights.json`), hỗ trợ chạy lại trực tiếp trong 1.5s.
    * **Continuous Online Learning:** Tinh chỉnh trọng số sau mỗi đợt qua `TrainStep()`.
  * **XAI Monitor (`[F1]`) & Suy luận chi tiết (`TacticalRationale`):**
    * Hiển thị **Sơ đồ kích hoạt nơ-ron thời gian thực (`16→32→16→4/4/1`)**, phân phối Softmax/Q-Policy và phân tích cụ thể từng hình thái trận địa (nhận diện *Căn cứ mở `0` tường* có bẫy/AoE/tỉa đơn vs *Mê cung*).
  * **Kiến trúc 1 Build – 2 Chế độ (`PrehistoricDeveloperMode`):**
    * **Player Mode (Mặc định):** AI chạy ngầm 100%, HUD tinh gọn mang tính nhập vai (`"TRINH SÁT LÀNG"`).
    * **Developer / Giảng viên Mode (`F9` / `Ctrl+Shift+D` / Cài đặt):** Mở khóa `[F1]` AI Monitor, `[H]` Heatmap & nhãn AI trên đầu khủng long.
* **Người trình bày:** Mai Vân Long
> **Speaker Notes:** Để vừa giữ trải nghiệm gọn gàng cho người chơi vừa phục vụ minh chứng học thuật cho Hội đồng, nhóm thiết kế kiến trúc 1 Build – 2 Chế độ. Khi bật Developer Mode bằng phím F9, Giảng viên có thể theo dõi trực tiếp đồ thị 500 episodes đã hội tụ, sơ đồ kích hoạt nơ-ron 16→32→16 theo thời gian thực và lý lẽ chiến thuật chi tiết.

---

## SLIDE 9: ĐỒ HỌA UNITY 6 URP & HỆ THỐNG 3 BẢN ĐỒ MÔI TRƯỜNG
* **Layout gợi ý:** Thẻ 3 bản đồ chiến thuật + Thông số kỹ thuật đồ họa URP.
* **Hình ảnh minh họa:** Ảnh tổng quan 3 bản đồ trong Unity 6 URP.
* **Nội dung trình chiếu:**
  * **Tối ưu hóa kết xuất Unity 6000.6.4f1 & URP:**
    * Forward Rendering Pass kết hợp **GPU Instancing** giảm thiểu Draw Calls.
    * Post-Processing (Bloom, Tonemapping, Vignette) & hệ thống bóng đổ **Shadow Distance 120m** với **4 tầng Cascade** (*Soft Shadows*).
  * **Hệ thống 3 bản đồ chuyên biệt:**
    1. **Thung Lũng Cổ Đại:** Rừng nguyên sinh, phòng tuyến gỗ truyền thống.
    2. **Hẻm Núi Dung Nham:** Tích hợp biến thể đột biến nham thạch (*Magma Raptor* nổ AOE khi chết, *Inferno Pterodactyl*, *Obsidian Ankylosaurus*, *T-Rex* sóng xung kích).
    3. **Núi Băng Tuyết:** Địa hình khắc nghiệt thử thách khả năng điều phối hỏa lực.
* **Người trình bày:** Đặng Thanh May
> **Speaker Notes:** Phần đồ họa được xây dựng trên nền tảng Unity 6 URP với hệ thống đổ bóng 4 tầng Cascade sắc nét ở cự ly 120m cùng 3 bản đồ sở hữu cơ chế đột biến môi trường riêng biệt.

---

## SLIDE 10: CHUYÊN BIỆT HÓA KHỦNG LONG GIÁP (SIEGE BREAKER), CÂN BẰNG ĐỘI HÌNH & CẦU GỖ
* **Layout gợi ý:** Trái: Chỉ số cân bằng & Cơ chế phá cầu | Phải: Ảnh thực tế phá tường & cầu.
* **Hình ảnh minh họa:** `Hình 3` (Phá hủy cầu gỗ và đồng bộ loại bỏ mặt sàn) & `Hình 15` (Ankylosaurus quật đuôi).
* **Nội dung trình chiếu:**
  * **Cân bằng đội hình (Giảm 40% mật độ đợt quái – hệ số `0.6x` & nâng thế mạnh từng loài):**
    * **Velociraptor (`RunnerDino`):** Tăng tốc độ lên `11.2f`, bổ sung khả năng né đòn `28%` (`DodgeChance = 0.28f`) lách ngang trên NavMesh.
    * **Ankylosaurus (`SiegeDino`):** Tầm quét `9.5m` (`WallDetectRadius = 8.5m`), sát thương `75` nhân **`5.2x`** lên công trình (`390 dmg/hit`), khóa mục tiêu biên NavMesh & quật đuôi `AnkyTailSmashRoutine`.
    * **T-Rex (`BossDino`):** Tăng tốc độ di chuyển lên `5.2f`, sát thương `260` (`3.5x` công trình).
  * **Đồng bộ phá hủy cầu gỗ (`Wall.DeactivateAssociatedBridgeFloors`):**
    * Khi cầu gỗ/dốc gỗ (`Bridge_Tribal` / `Ramp_Tribal`, `3500 HP`) sập, hệ thống tự động loại bỏ phần mặt sàn hiển thị lẫn collider tương ứng bên dưới (`CarveOutSmoothFloorUnderCollapsedBridge`), và phục hồi nguyên trạng khi chơi lại.
* **Người trình bày:** Đặng Thanh May
> **Speaker Notes:** Nhóm tiến hành cân bằng lại nhịp độ chiến đấu bằng cách giảm 40% số lượng quái mỗi đợt nhưng tăng mạnh bản sắc từng loài: Velociraptor nhanh và có khả năng né đòn 28%, T-Rex tốc độ 5.2f, còn Ankylosaurus đạt 390 sát thương mỗi đòn quật đuôi phá tường và cầu gỗ. Khi nhịp cầu bị phá hủy, mặt sàn tương ứng bên dưới cũng biến mất đồng bộ cả hình ảnh lẫn va chạm.

---

## SLIDE 11: TỐI ƯU HÓA TRẢI NGHIỆM DI ĐỘNG & ĐA NỀN TẢNG
* **Layout gợi ý:** 3 cột tính năng (Cảm ứng đa điểm – Radar & UI – Đóng gói tự động).
* **Hình ảnh minh họa:** Giao diện HUD & Radar 2D trên màn hình tỉ lệ di động.
* **Nội dung trình chiếu:**
  * **Điều khiển cảm ứng đa điểm (`MobileTouchController`):**
    * Vuốt 1 ngón: Di chuyển camera tự do | Vuốt 2 ngón: Xoay góc nhìn $360^\circ$.
    * Chụm / Mở 2 ngón (*Pinch-to-zoom*): Thu phóng chiến trường mượt mà.
    * Chạm trực tiếp: Đặt tháp phòng ngự hoặc triệu hồi khủng long.
  * **Tối ưu hóa giao diện & bộ nhớ:**
    * Radar chiến thuật 2D (`TacticalMinimap2D`) cập nhật vị trí địch/tháp thời gian thực.
    * Chuẩn hóa tỷ lệ màn hình 720p/1080p/2K, khóa ổn định **60 FPS** và tự động dọn rác bộ nhớ sau mỗi đợt.
  * **Công cụ xuất bản tự động:** Hỗ trợ xuất trực tiếp Windows (`.exe`), Android (`.apk`) và WebGL.
* **Người trình bày:** Đặng Thanh May
> **Speaker Notes:** Toàn bộ giao diện và cơ chế điều khiển cảm ứng đa điểm được tối ưu hóa để duy trì mức 60 FPS ổn định trên thiết bị di động mà vẫn đầy đủ tính năng chiến thuật như bản PC.

---

## SLIDE 12: SA BÀN AR TABLETOP 6-DOF & SPATIAL BOUNDARY CULLING
* **Layout gợi ý:** Quy trình 3 bước chuyển đổi không gian AR + Ảnh sa bàn trên mặt bàn thật.
* **Hình ảnh minh họa:** `Hình 9` (Sa bàn AR Tabletop trên nền thế giới thực với hiệu ứng đổ bóng).
* **Nội dung trình chiếu:**
  * **Chế độ Sa bàn AR Tabletop (Phím `R` / Nút `CHẾ ĐỘ AR`):**
    * **Spatial Tabletop Scaling:** Thu nhỏ toàn bộ bản đồ chiến trường $64 \times 64$ vào khối sa bàn gọn gàng kích thước **$0.8\text{m} \times 0.8\text{m} \times 0.4\text{m}$** trên mặt bàn thật.
    * **Spatial Boundary Culling:** Tự động cắt bỏ 100% địa hình ngoại biên thừa, chỉ giữ lại đảo chiến thuật trung tâm kèm tường chắn hư ảo.
    * **Tương tác 6-DOF trực quan:** Kết hợp Camera Pass-Through với bộ cử chỉ xoay 2 ngón, chụm phóng to/thu nhỏ và kéo dịch chuyển sa bàn.
* **Người trình bày:** Đặng Thanh May
> **Speaker Notes:** Khi kích hoạt chế độ AR, hệ thống tự động cắt bỏ cảnh quan thừa xung quanh và thu gọn toàn bộ chiến trường thành một sa bàn 3D đặt vừa vặn trên mặt bàn làm việc thực tế.

---

## SLIDE 13: SHADER ĐỔ BÓNG TƯƠNG TÁC THỰC TẾ `ARShadowMatte`
* **Layout gợi ý:** Trái: Giải thuật & đoạn mã HLSL cốt lõi | Phải: Phân tích hiệu ứng thị giác.
* **Hình ảnh minh họa:** Cận cảnh bóng đổ của tháp canh và khủng long in xuống nền mặt bàn thật (`Hình 9`).
* **Nội dung trình chiếu:**
  * **Bài toán thị giác trong AR:** Các vật thể ảo 3D thường có cảm giác "lơ lửng" nếu thiếu bóng đổ in lên bề mặt thực tế từ camera.
  * **Giải pháp Shader URP `Custom/URP_ARShadowMatte`:**
    * Sử dụng chế độ hòa trộn nhân màu: **`Blend DstColor Zero`**, `ZWrite Off`, `Cull Off`.
    * Bề mặt nhận bóng trong suốt 100% với màu nền camera thực tế, chỉ làm tối các điểm pixel nhận `shadowAttenuation` từ `Directional Light`.
  * **Hiệu quả:** Công trình và khủng long đổ bóng mềm mại xuống mặt bàn thật, xóa nhòa ranh giới ảo – thực.
* **Người trình bày:** Đặng Thanh May
> **Speaker Notes:** Nhờ lập trình shader URP ARShadowMatte sử dụng phép hòa trộn nhân màu DstColor Zero, bóng của từng tháp canh và khủng long được in trực tiếp lên nền camera thật, tạo cảm giác chân thực cao.

---

## SLIDE 14: HỆ THỐNG TÀI KHOẢN TÙ TRƯỞNG & ĐỒNG BỘ ĐA THIẾT BỊ
* **Layout gợi ý:** Trái: Quy trình xác thực & đồng bộ | Phải: Ảnh giao diện đăng nhập & BXH trong game.
* **Hình ảnh minh họa:** `Hình 11` (Giao diện PrehistoricAuthDialog) & `Hình 12` (Bảng xếp hạng trong Unity).
* **Nội dung trình chiếu:**
  * **Xác thực Tài khoản Tù Trưởng (`PrehistoricAuthDialog`):**
    * Đăng ký / Đăng nhập nhanh bằng **Tên Tù Trưởng** và **Mã PIN (4–8 ký tự)**.
    * Bảo mật mật mã bằng hàm băm **SHA-256** trước khi lưu vào cơ sở dữ liệu đám mây.
  * **Đồng bộ hóa tiến trình 2 chiều & Cô lập theo từng bản đồ:**
    * Tách riêng tiến trình từng bản đồ (`MapDefenseProfiles[3]`, `MapAssaultProfiles[3]` trong `PrehistoricSaveManager`), đảm bảo qua màn ở bản đồ này độc lập với các bản đồ khác và giữ đúng màn hiện tại khi chơi lại.
    * Khôi phục toàn bộ tiến trình trên thiết bị mới trong **$< 0.5\text{ giây}$**.
  * **Bảng xếp hạng Toàn Cầu trực tiếp:** Đồng bộ danh sách Top Tù Trưởng thật từ Cloud API hiển thị ngay trong game.
* **Người trình bày:** Nguyễn Phan Anh Khoa
> **Speaker Notes:** Hệ thống Tài khoản Tù Trưởng sử dụng mã PIN băm SHA-256 để đồng bộ tiến trình độc lập theo từng bản đồ cùng bảng xếp hạng trực tiếp giữa PC, Android và WebGL.

---

## SLIDE 15: HYBRID CLOUD (RAILWAY PAAS & DOCKER) + WEB DASHBOARD NÂNG CẤP
* **Layout gợi ý:** Chia 2 cột (Trái: Hạ tầng Railway & Docker | Phải: Web Dashboard 11 tham số & Biểu đồ 8 đường).
* **Hình ảnh minh họa:** `Hình 13` (Web Dashboard BXH) & `Hình 16` (Biểu đồ Archetype Softmax & Sandbox).
* **Nội dung trình chiếu:**
  * **Kiến trúc Đám mây Lai (Hybrid Cloud):**
    * **Production Cloud (Railway PaaS):** Triển khai live 24/7 trên nhánh `main` (`.../dashboard`, `.../docs`).
    * **Local Microservices (Docker):** Đóng gói Python 3.10, FastAPI, PyTorch CPU & SQLite trong Docker Image gọn nhẹ (**$< 180\text{ MB}$**).
  * **Web Dashboard & Mô hình Suy luận Máy Chủ (`model.py` + `IOCloudManager.cs`):**
    * **Sandbox tương tác 11 tham số:** Đủ Đợt, Vàng, Máu Làng, Cung, Nỏ, Bắn Đá, **Cột Tạo Sét**, **Tháp Băng/Hắc Ín**, Bẫy Chông, Tường & **Chiến binh NPC** kèm nút kịch bản mẫu.
    * **Biểu đồ Telemetry 8 đường riêng biệt** + cột Nhật ký đủ 8 loại công trình/đơn vị và lọc BXH đa tầng bằng SQL `ROW_NUMBER()`.
* **Người trình bày:** Nguyễn Phan Anh Khoa
> **Speaker Notes:** Backend FastAPI triển khai trên Railway Cloud và Docker được nâng cấp đồng bộ từ Unity Telemetry đến Web Dashboard: Sandbox hỗ trợ đầy đủ 11 tham số bao gồm Cột Tạo Sét và Chiến binh NPC, còn biểu đồ Telemetry hiển thị riêng biệt 8 đường phòng thủ theo thời gian thực.

---

## SLIDE 16: KIỂM THỬ TỰ ĐỘNG HỆ THỐNG BACKEND (PYTEST 13/13 PASSED)
* **Layout gợi ý:** Thẻ kết quả 100% PASSED nổi bật + Danh sách nhóm test cases.
* **Hình ảnh minh họa:** Terminal kết quả chạy `pytest` đạt `13/13 PASSED`.
* **Nội dung trình chiếu:**
  * **Bộ kiểm thử tích hợp tự động (`backend/tests/test_api.py`) – Đạt 13/13 PASSED (100%):**
    * **Hạ tầng & Dashboard:** `test_root_endpoint`, `test_health_check_and_model_liveness`, `test_dashboard_endpoint`, `test_remote_liveops_config`.
    * **Xác thực & Cloud Save:** `test_account_register_and_login`, `test_accounts_listing`, `test_cloud_save_and_load_lifecycle`, `test_sqlite_persistence_survives_new_client`.
    * **Suy luận AI & ONNX:** `test_predict_wave_inference_schema`, `test_adaptive_counter_mechanisms` *(căn cứ mở 0 tường, Cột Sét, Hắc Ín, NPC, Boss)*, `test_onnx_model_file_integrity`.
    * **Telemetry & BXH:** `test_telemetry_stream_logging_and_summary`, `test_leaderboard_submission_and_retrieval`.
* **Người trình bày:** Nguyễn Phan Anh Khoa
> **Speaker Notes:** Toàn bộ 13 kịch bản kiểm thử tự động cho hệ thống API, xác thực tài khoản, lưu trữ SQLite bền vững, logic AI thích ứng đa tham số và mô hình ONNX đều vượt qua 100%.

---

## SLIDE 17: BENCHMARK HIỆU NĂNG ĐA NỀN TẢNG & ĐÁNH GIÁ NÂNG CẤP
* **Layout gợi ý:** 2 bảng số liệu benchmark rõ ràng, dễ đối chiếu.
* **Hình ảnh minh họa:** Biểu đồ cột so sánh FPS và độ trễ AI trên 3 nền tảng.
* **Nội dung trình chiếu:**
  * **Bảng 1: Hiệu năng thực tế trên PC, Android & WebGL:**

| Nền tảng thử nghiệm | Tốc độ khung hình (FPS) | Độ trễ AI (Latency) | Tiêu thụ RAM |
| :--- | :---: | :---: | :---: |
| **PC Windows (Core i7, RTX 3060)** | **120 – 144 FPS** | `< 0.05 ms` (C#) / `80 ms` (Cloud) | $\approx 410\text{ MB}$ |
| **Android (Snapdragon 870, 8GB)** | **60 FPS ổn định** | `< 0.08 ms` (On-device C#) | $\approx 280\text{ MB}$ |
| **WebGL (Chrome / Edge)** | **60 FPS mượt mà** | `< 0.10 ms` (WebAssembly) | $\approx 320\text{ MB}$ |

  * **Bảng 2: Hiệu quả các nâng cấp kỹ thuật lõi:**

| Thành phần nâng cấp | Phương án đề xuất | Hiệu quả đạt được |
| :--- | :--- | :--- |
| **Precomputed $A^*$ 3 Lộ Trình** | Tính `4.2ms` trong 5s chuẩn bị, cô lập màu | **`0 ms` runtime**, phân biệt Cánh Trái / Phải rõ nét |
| **Siege Breaker & Bridge Removal** | Quét `9.5m`, `5.2x` (`390 dmg`), xóa sàn cầu gãy | Phá công trình & dọn mặt sàn đồng bộ |
| **Full State Restoration** | `ResetEntireVillage()` & `Wall.FullRestore()` | Toàn vẹn **100%** trạng thái hiệp đấu |
| **1 Build – 2 Chế độ (`F9`)** | `PrehistoricDeveloperMode` tách Player / Dev XAI | HUD sạch cho người chơi, đủ XAI cho Giảng viên |

* **Người trình bày:** Nguyễn Phan Anh Khoa
> **Speaker Notes:** Kết quả benchmark chứng minh hệ thống đạt 120 đến 144 FPS trên PC và giữ vững 60 FPS ổn định trên cả Android lẫn WebGL, đồng thời hoàn thiện cả luồng XAI, phá hủy cầu gỗ đồng bộ và tách biệt 2 chế độ trên cùng một bản build.

---

## SLIDE 18: ĐÓNG GÓI SẢN PHẨM & HƯỚNG DẪN TRIỂN KHAI
* **Layout gợi ý:** 4 thẻ gói sản phẩm nộp bài + Link truy cập trực tiếp Railway Cloud.
* **Hình ảnh minh họa:** Cấu trúc thư mục gói nộp bài & Giao diện Swagger UI `/docs`.
* **Nội dung trình chiếu:**
  * **Trải nghiệm trực tuyến không cần cài đặt (Railway PaaS 24/7):**
    * **Web Dashboard:** `https://io-cloud-ai-backend-production.up.railway.app/dashboard`
    * **Swagger API Docs:** `https://io-cloud-ai-backend-production.up.railway.app/docs`
  * **Bộ sản phẩm đóng gói hoàn chỉnh:**
    1. **Unity 6 Project & Scene chính:** `Assets/LlamAcademy/Dinos/Scenes/Dinos.unity`.
    2. **Bản cài đặt PC Windows:** Xuất tự động qua `Prehistoric TD -> Build Nhanh (.exe)`.
    3. **Bản cài đặt Android:** `Build_Android/AdaptiveTowerDefense3D.apk`.
    4. **Gói nộp đồ án tổng hợp:** `Packages_Submission/AdaptiveTowerDefense3D_CompletePackage.unitypackage` kèm báo cáo, slide và kịch bản demo.
* **Người trình bày:** Nguyễn Phan Anh Khoa
> **Speaker Notes:** Hệ thống backend và Web Dashboard đang chạy trực tuyến 24/7 trên Railway để Thầy Cô kiểm tra trực tiếp. Ngoài ra nhóm cũng đóng gói tự động đầy đủ bản chạy Windows, file cài đặt Android APK và Unity Package hoàn chỉnh.

---

## SLIDE 19: PHÂN CÔNG CÔNG VIỆC & ĐỐI CHIẾU RUBRIC ĐÁNH GIÁ
* **Layout gợi ý:** Bảng phân công 3 thành viên (trên) + Bảng tổng hợp Rubric 100% (dưới).
* **Hình ảnh minh họa:** Biểu đồ tròn tỷ trọng Rubric (30% - 25% - 20% - 15% - 10%).
* **Nội dung trình chiếu:**
  * **Phân công nhiệm vụ nhóm (Hoàn thành 100% xuyên suốt 7 giai đoạn):**

| Thành viên | MSSV | Vai trò & Module phụ trách chính | Mức hoàn thành |
| :--- | :---: | :--- | :---: |
| **Mai Vân Long** *(Trưởng nhóm)* | `23730631` | Kiến trúc tổng thể, Threat-Aware $A^*$, On-Device Neural Net (`16→32→16→4/4/1`), 1 Build – 2 Chế độ, AR Tabletop 6-DOF & `ARShadowMatte`, Tài khoản Cloud, Save từng map & Full State Restoration | **100%** |
| **Đặng Thanh May** | `23720441` | Đồ họa Unity 6 URP, 3 Bản đồ & đột biến môi trường, cân bằng -40% đợt quái & vai trò từng loài, phá hủy cầu gỗ, tối ưu Camera & UI/UX | **100%** |
| **Nguyễn Phan Anh Khoa** | `23696801` | Backend FastAPI, Web Dashboard (Sandbox 11 tham số & Biểu đồ 8 đường), suy luận `model.py` đa tham số, lọc BXH SQL Window Function, Pytest `13/13` & Railway PaaS | **100%** |

  * **Đối chiếu Rubric học phần:** Công nghệ mới AI/ML/AR (**30%**), Kiến trúc Hybrid Cloud (**25%**), Hoàn thiện sản phẩm (**20%**), Tối ưu đa nền tảng (**15%**), Báo cáo & Nhật ký (**10%**) $\to$ **Đạt 100% yêu cầu**.
* **Người trình bày:** Nguyễn Phan Anh Khoa
> **Speaker Notes:** Trong suốt 7 giai đoạn triển khai, 3 thành viên đã phối hợp chặt chẽ, phân chia rõ ràng các mảng kiến trúc AI/AR, đồ họa URP và hệ thống Cloud Backend, hoàn thành 100% các tiêu chí theo Rubric môn học.

---

## SLIDE 20: KẾT LUẬN, HƯỚNG PHÁT TRIỂN & HỎI ĐÁP (Q&A)
* **Layout gợi ý:** Trái: Tổng kết thành quả | Phải: 3 hướng phát triển tương lai + Lời cảm ơn.
* **Hình ảnh minh họa:** Ảnh tổng hợp chiến thắng / Sa bàn AR Tabletop.
* **Nội dung trình chiếu:**
  * **Tổng kết thành quả:**
    * Hoàn thiện game chiến thuật 3D đối xứng 2 chế độ với đồ họa Unity 6 URP mượt mà trên PC, Android và WebGL.
    * Tích hợp hiệu quả Threat-Aware $A^*$ (`+322%` sống sót), mạng nơ-ron đa nhiệm On-Device/Cloud kèm XAI Monitor.
    * Triển khai hoàn chỉnh Sa bàn AR Tabletop đổ bóng thực tế và hạ tầng Hybrid Cloud Railway/Docker 24/7.
  * **Hướng phát triển tương lai:**
    1. **Real-time Multiplayer PvP:** Đối kháng trực tiếp giữa người chơi Thủ Thành và Công Thành qua WebSocket.
    2. **Multi-Agent PPO:** Học tăng cường đa tác tử giúp bầy khủng long phối hợp chiến thuật vi mô.
    3. **Spatial Computing:** Mở rộng trải nghiệm AR lên kính thực tế hỗn hợp thế hệ mới (*Apple Vision Pro*, *Meta Quest 3*).
  * **Cảm ơn Quý Thầy Cô và các bạn đã lắng nghe! Kính mời Hội đồng đặt câu hỏi phản biện.**
* **Người trình bày:** Cả 3 thành viên
> **Speaker Notes:** Trên đây là toàn bộ phần trình bày đồ án Dual Tactics: Clash of Eras của nhóm chúng em. Nhóm em xin chân thành cảm ơn Quý Thầy Cô đã theo dõi và rất mong nhận được những ý kiến đóng góp, phản biện từ Hội đồng ạ.