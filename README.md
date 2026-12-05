# 歌詞搜尋器 LyricsFinder

一支專為 **Windows** 打造的輕量原生桌面應用程式（C# / .NET 8 WPF），支援線上即時搜尋歌詞、歌詞片段反查歌曲、本機音樂檔掃描與配對、自動簡繁轉換，以及離線收藏與搜尋紀錄管理。

## 主要功能

- **線上即時搜尋**
  - 支援依 **歌名／歌手／專輯** 搜尋，並支援 **歌詞片段反查歌曲**（只記得幾句歌詞也能找到）
  - 整合免費免金鑰的多來源歌詞引擎（LRCLIB、網易雲音樂、Lyrics.ovh 備援）
- **本機音樂檔掃描與配對**
  - 支援選取資料夾或單一／多個音檔（`.mp3`、`.flac`、`.m4a`、`.wav`、`.ogg`、`.wma`、`.aac`、`.opus`）
  - 自動讀取音檔內建標籤（TagLibSharp），若無標籤則自動解析檔名（如 `歌手 - 歌名.mp3`）
  - 支援單曲配對、全部自動配對，以及批次匯出與音檔同名的 `.txt` 純文字歌詞檔
- **純文字歌詞檢視與操作**
  - 自動清除時間軸標記（如 `[00:12.34]`），呈現乾淨的純文字歌詞
  - 支援 **一鍵複製**、**另存 `.txt`**、**放大／縮小字體**
- **自動簡繁轉換**
  - 內建簡體轉繁體功能（視窗右下角可隨時開關，預設開啟）
- **收藏清單與搜尋歷史**
  - 「我的最愛」儲存於本機（`%AppData%\LyricsFinder\data.json`），無網路也能離線閱讀與篩選
  - 自動保存最近 50 筆搜尋紀錄，雙擊即可快速重查
- **尋找 MP3 與內建試聽播放器**
  - **本機 MP3 搜尋**：非同步掃描資料夾／磁碟內的 `.mp3` 檔案，支援依歌名、歌手、專輯與檔名即時篩選、開啟所在資料夾，並可一鍵連動查詢歌詞
  - **線上試聽與免費 MP3**：支援 iTunes 30 秒官方試聽與 Internet Archive 公開免費 MP3 搜尋與下載
  - **內建試聽播放器**：支援播放／暫停、停止、拖曳進度條與音量調整

## 直接下載 Windows 執行檔（`.exe`）

每次推送至 `main` 分支時，GitHub Actions 會自動在 Windows 環境編譯並打包免安裝單一執行檔：

1. 前往本專案的 **[Actions](../../actions)** 分頁
2. 點選最新一筆成功的 **Build Windows Executable** 執行紀錄
3. 在頁面的 **Artifacts** 區塊下載 **`LyricsFinder-win-x64`**，解壓後直接雙擊 `LyricsFinder.exe` 即可使用（已內含 .NET 執行環境，無需額外安裝）

## 本機開發與自行建置（Windows）

需求：[.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)（Windows 10 / 11）

```powershell
# 還原套件並執行單元測試
dotnet test tests/LyricsFinder.Core.Tests/LyricsFinder.Core.Tests.csproj

# 直接啟動 WPF 應用程式
dotnet run --project src/LyricsFinder.App/LyricsFinder.App.csproj

# 打包為單一免安裝 Windows .exe
dotnet publish src/LyricsFinder.App/LyricsFinder.App.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -o publish/win-x64
```
