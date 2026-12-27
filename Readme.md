<img width="1920" height="1080" alt="UA_Stitched_Compare" src="https://github.com/user-attachments/assets/3ca3645f-f917-45a3-88b6-b08a23066086" />

udonAtmos — neunOrchid

An all-in-one Time, Weather, and Wind system for VRChat worlds (UdonSharp), complete with an in-world control menu and editor tools.
VRChat ワールド向けの時間・天気・風力統合システム（UdonSharp）です。ワールド内操作メニューとエディタツールが付属します。

━━━━━━━━━━━━━━━━━━━━
■ Features / 主な機能
━━━━━━━━━━━━━━━━━━━━

[EN]
• Time System: Sun/moon angles and day-night cycle with quick presets and smooth transitions.
• Weather System: Linked clouds, rain, and surface wetness with linear, steady transitions when switching presets.
• Wind System: Global wind direction and speed control, obstacle-aware flow map baking, and a pure directional arrow preview (arrows scale and shift color by wind speed).
• In-World Menu: One-click World Space menu connected directly to Time, Weather, and Wind modules.
• Editor Tools (EN / 日本語 / 中文):
- udonAtmos Installer: One-click setup / repair for your scene.
- udonAtmos: Live parameter tuning and preset previews.
- Wind Field Baker: Bake 4-dir / 8-dir wind flow maps from scene colliders.
- Image Stitcher: Diagonal feather-blending for same-angle comparison shots (no dividers, adjustable ratios) with built-in brand watermarking.

[JP]
• 時間システム：太陽・月の角度と昼夜サイクル。クイックプリセットと滑らかな遷移に対応。
• 天気システム：雲量・雨・地面の濡れが連動。プリセット切り替え時も一定の速度で自然に変化します。
• 風力システム：全体の風向・風速制御、コライダーに基づく障害物回り込みのベイク、風速に応じて長さ・色が変わる矢印プレビュー付き。
• ワールド内メニュー：時間・天気・風力を直接操作できる World Space メニューをワンクリック生成。
• エディタツール（EN / 日本語 / 中文 対応）：
- udonAtmos Installer：シーンへのワンクリック導入・修復
- udonAtmos：エディタ上でのパラメータ調整・プリセット確認
- Wind Field Baker：4方向 / 8方向の風向マップを一括ベイク
- Image Stitcher：同アングルの比較画像を境界線なしの斜めぼかしで結合（比率調整可・透かし自動付与）

━━━━━━━━━━━━━━━━━━━━
■ How to Use / 導入方法
━━━━━━━━━━━━━━━━━━━━

1. Import the unitypackage into your VRChat World project.
unitypackage を VRChat ワールドプロジェクトにインポートします。
2. Open `neunOrchid → udonAtmos Installer` and click Install.
上部メニュー `neunOrchid → udonAtmos Installer` からワンクリックで導入します。
3. (Optional) Generate the in-world menu from the menu bar, and add Colliders to walls/obstacles before baking wind flow maps.
（任意）ワールド内メニューを生成できます。風向ベイクを行う場合は、壁や障害物に Collider を付けておいてください。

━━━━━━━━━━━━━━━━━━━━
■ Requirements & Notes / 動作環境・注意事項
━━━━━━━━━━━━━━━━━━━━

• Dependencies: VRChat SDK3 - Worlds & UdonSharp
• Platform: PCVR / PC (Not tested for Quest)
• Included fonts in `Branding/` (`Cinzel`, `Shippori Mincho`, `Source Han Serif CN`) are licensed under SIL OFL 1.1.

━━━━━━━━━━━━━━━━━━━━
■ Credit / クレジット (Free to Use / 無料)
━━━━━━━━━━━━━━━━━━━━

Free to use! If you use udonAtmos in a published VRChat world, please credit me in the world description or on a credit board:
無料でお使いいただけます。公開ワールドで使用される際は、ワールド説明文やクレジット欄などに以下の表記を入れていただけると嬉しいです。

> udonAtmos by neunOrchid
