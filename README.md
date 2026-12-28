# Shift Flow

An offline-first Android application for shift and hourly workers to manage multiple workplaces, log irregular shifts, calculate multi-tier wages, and track schedules directly from the home screen. Built with **.NET MAUI (.NET 10)**, **C#**, and **SQLite**.

---

## Overview

Part-time and shift workers often juggle multiple workplaces with different pay rates, overtime thresholds, late penalty rules, and unpaid breaks. **Shift Flow** provides a fast, privacy-focused, **Offline-First** solution: all data and wage calculations stay 100% on-device with no account required and zero server dependency.

---

## Core Features

* **Multi-Workplace Management:** Create, edit, and archive separate workplaces, each with its own color accent, hourly rate, OT threshold/multiplier, holiday multiplier, late penalty policy, and quick shift presets.
* **Flexible Shift Logging:**
  * Support for multiple time slots per shift day and automatic overlap warnings across workplaces.
  * **Unpaid Lunch Break** deduction (hours and minutes) automatically excluded from total hours and earnings.
  * **Shift Role / Position** selection (e.g., packing, cashier, or custom) combined with **Coworker Tags** managed in SQLite.
  * Support for holidays, cover shifts, late minutes, and custom penalty adjustments.
* **Interactive Calendar & Weekly View:** Dedicated weekly and monthly views with quick month/year jump pickers and expandable shift details.
* **Earnings Analytics Dashboard:** Monthly KPI summaries, weekly earnings bar chart, regular vs. OT hour ratio, and top coworkers.
* **Customizable Native Android Widget:**
  * Vertical 7-day schedule layout with rounded pill tags for **Shift Time**, **Workplace**, **Role**, **Coworkers**, and **Lunch Break**.
  * **Per-part color customization** with live preview and automatic contrasting text colors.
  * Automatic sync on shift save/edit/delete, app sleep, and daily at midnight (`ACTION_MIDNIGHT_SYNC`).
* **Personalization:** Light/Dark mode, custom accent color presets or hex codes, and optional custom background wallpaper with adjustable opacity and aspect mode.
* **In-App OTA Updater:** One-tap update check, APK download, and Android package installation via GitHub Releases.

---

## Architecture & Engineering Highlights

* **MVVM & Source Generators:** Built with `CommunityToolkit.Mvvm` (`[ObservableProperty]`, `[RelayCommand]`) for clean separation between Views, ViewModels, Models, and Services.
* **Local Persistence:** `sqlite-net-pcl` with `SQLitePCLRaw` for fast, reliable on-device ACID storage. Rule snapshots are saved per shift so editing workplace settings later never alters historical wages.
* **Native Android Integration:** Custom `AppWidgetProvider` (`RemoteViews` with dynamic API 31+ background tinting), `AlarmManager` midnight sync, and `FileProvider` self-update pipeline.
* **Compile-Time XAML (`SourceGen`):** Uses `MauiXamlInflator: SourceGen` for faster startup and reduced runtime overhead.

---

## Installation (Android)

Requires **Android 10.0+ (API Level 29+)**.

1. Open the **Releases** page on your Android device.
2. Download the latest signed APK (`com.companyname.shifttracker.app-Signed.apk`).
3. Tap the file to install (allow *"Install unknown apps"* if prompted).
4. After updating an existing install, remove and re-add the home screen widget if the updated layout does not appear immediately.

---

## Developer Guide

### Prerequisites
* .NET 10.0 SDK with the `.NET MAUI` workload.
* Visual Studio with the *.NET Multi-platform App UI development* workload (or VS Code / CLI).
* Android SDK (API Level 29+).

### Build & Publish Signed APK
```bash
# Clone the repository
git clone https://github.com/VATPPP/parttime-shift-tracker.git
cd parttime-shift-tracker

# Restore dependencies
dotnet restore

# Publish signed Release APK
dotnet publish src/ShiftTracker.App/ShiftTracker.App.csproj \
    -f net10.0-android \
    -c Release \
    -p:AndroidPackageFormat=apk \
    -p:AndroidKeyStore=true \
    -p:AndroidSigningKeyStore="/path/to/shifttracker.keystore" \
    -p:AndroidSigningKeyAlias=shifttracker \
    -p:AndroidSigningStorePass="<store-password>" \
    -p:AndroidSigningKeyPass="<key-password>"
```

---

## Tech Stack

| Layer | Technology |
| :--- | :--- |
| **Framework** | .NET MAUI (.NET 10.0) |
| **Target Platform** | Android 10.0+ (API Level 29+) |
| **Language** | C# |
| **Architecture** | MVVM (`CommunityToolkit.Mvvm` 8.4.2) |
| **Database** | SQLite (`sqlite-net-pcl`, `SQLitePCLRaw`) |
| **Android APIs** | AppWidgetProvider, AlarmManager, FileProvider, SharedPreferences |

---

## License

This project is licensed under the [MIT License](LICENSE).
