UILobby - Sprite assets đã tách tự động

- Sprites/: 32 PNG riêng, nền trong suốt.
- UILobby_Cleaned_Spritesheet.png: spritesheet cùng kích thước ảnh gốc; chỉ loại bỏ viền rác sát mép canvas (2 px).
- Preview.jpg: ảnh xem nhanh.
- manifest.json: bounding box của từng sprite trên ảnh gốc.

Cách dùng:
1. Giải nén thư mục Sprites vào Assets/Sprites trong Unity.
2. Chọn toàn bộ PNG trong Unity.
3. Inspector: Texture Type = Sprite (2D and UI), Apply.
4. Mỗi PNG đã là một sprite riêng, không cần Sprite Editor > Slice.

Ảnh gốc là 2048 x 1143 RGBA. Nội dung sprite không bị vẽ lại, đổi màu hay thay đổi chi tiết; chỉ cắt theo vùng alpha, gom các chi tiết rất gần nhau và thêm 4 px padding trong suốt.
