# G15 Backlight Implementation Plan

> Hardware-validation correction (2026-09-21): the target controller reports `Feature=0 / Input=34 / Output=34`. Feature-only transport instructions below are superseded for that exact layout by Windows Output/Input control reports (`HidD_SetOutputReport` / `HidD_GetInputReport`). A true `Feature=34` endpoint retains the Feature path. Both use a fresh 34-byte buffer with report ID zero. On the validated Output/Input endpoint, accept either an exact echo or a non-echo response with matching `0x03` protocol header and command byte; the Feature path still rejects an exact echo.

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build a small Windows application that controls the four-zone RGB keyboard of this Dell G15 5511 without AWCC while coexisting with TCC.

**Architecture:** A WinForms shell calls a testable coordinator that owns settings persistence, serialized hardware operations, and resume restoration. The hardware adapter uses HidSharp to enumerate only `187C:0550`, encodes only the whitelisted `0x27` color and `0x26` dimming reports, and opens the device only for a bounded apply operation.

**Tech Stack:** C# 12, .NET 8 Windows Forms, HidSharp 2.6.4, System.Text.Json, MSTest 4.3.3, Windows 10 x64.

**Spec:** `docs/superpowers/specs/2026-09-21-g15-backlight-design.md`

## Global Constraints

- Target `net8.0-windows` and Windows 10 x64.
- Match only HID vendor `0x187C` and product `0x0550`; reject zero or multiple matches.
- Every AlienFX protocol payload is exactly 33 bytes and starts with `0x03`; every HID Feature Report buffer is exactly 34 bytes with HID Report ID `0x00` followed by that payload.
- The only device commands are `0x27` for color and `0x26` for dimming.
- The only valid zones are `0`, `1`, `2`, and `3`.
- Never expose reset, SPI/firmware, animation-save, default-animation, driver-install, registry, scheduled-task, BIOS, fan, thermal, or power-limit operations.
- Do not request elevation automatically.
- Save settings and logs only below `%LocalAppData%\G15Backlight`.
- Do not write to hardware on first launch or after an invalid settings file; restore only a previously successful saved setting.
- Keep TCC independent and untouched.
- Publish a framework-dependent, single-file `win-x64` executable and include source, tests, README, GPL-3.0, and third-party notices.

## Review Focus

- First launch, missing configuration, or invalid JSON must show defaults without writing to the HID device; Task 4 and Task 5 pin this behavior.
- More than one matching `187C:0550` HID endpoint must be treated as ambiguous and must not choose the first device; Task 3 pins this behavior.
- A color write that succeeds followed by a dimming failure must not persist the new settings; Task 3 and Task 5 pin this behavior.
- Repeated resume notifications must coalesce and never overlap with a user apply operation; Task 5 pins this behavior.
- A valid HID ID with a maximum Feature Report length other than 34 must be rejected before any transfer; Task 3 pins this behavior.

---

## Planned File Structure

```text
G15Backlight.sln
Directory.Build.props
.gitignore
LICENSE
THIRD-PARTY-NOTICES.md
README.zh-CN.md
src/G15Backlight/
  G15Backlight.csproj
  Program.cs
  Models/LightingMode.cs
  Models/RgbColor.cs
  Models/BacklightSettings.cs
  Protocol/AlienFxPacketEncoder.cs
  Protocol/HidFeatureReportCodec.cs
  Devices/DeviceErrorKind.cs
  Devices/BacklightDeviceException.cs
  Devices/HidEndpoint.cs
  Devices/IHidGateway.cs
  Devices/HidSharpGateway.cs
  Devices/IBacklightDevice.cs
  Devices/G15HidBacklightDevice.cs
  Persistence/ISettingsStore.cs
  Persistence/SettingsLoadResult.cs
  Persistence/JsonSettingsStore.cs
  Logging/IAppLogger.cs
  Logging/RollingFileLogger.cs
  Application/OperationResult.cs
  Application/IAsyncDelay.cs
  Application/SystemDelay.cs
  Application/BacklightCoordinator.cs
  Power/IPowerResumeMonitor.cs
  Power/PowerResumeMonitor.cs
  UI/UiState.cs
  UI/UiStateMapper.cs
  UI/MainForm.cs
  UI/MainForm.Layout.cs
tests/G15Backlight.Tests/
  G15Backlight.Tests.csproj
  TestSupport/TemporaryDirectory.cs
  Models/BacklightSettingsTests.cs
  Protocol/AlienFxPacketEncoderTests.cs
  Devices/G15HidBacklightDeviceTests.cs
  Persistence/JsonSettingsStoreTests.cs
  Logging/RollingFileLoggerTests.cs
  Application/BacklightCoordinatorTests.cs
  UI/UiStateMapperTests.cs
```

Each production file owns one responsibility. Tests reference the application project and replace hardware, persistence, delay, and logging through the interfaces above.

### Task 1: Bootstrap the solution and validated settings model

**Files:**
- Create: `Directory.Build.props`
- Create: `.gitignore`
- Create: `G15Backlight.sln`
- Create: `src/G15Backlight/G15Backlight.csproj`
- Create: `src/G15Backlight/Models/LightingMode.cs`
- Create: `src/G15Backlight/Models/RgbColor.cs`
- Create: `src/G15Backlight/Models/BacklightSettings.cs`
- Create: `tests/G15Backlight.Tests/G15Backlight.Tests.csproj`
- Create: `tests/G15Backlight.Tests/TestSupport/TemporaryDirectory.cs`
- Create: `tests/G15Backlight.Tests/Models/BacklightSettingsTests.cs`

**Interfaces:**
- Consumes: none.
- Produces: `LightingMode`, `RgbColor`, and `BacklightSettings.CreateDefault()` / `BacklightSettings.IsValid()` for every later task.

- [ ] **Step 1: Install a repo-local .NET 8 SDK because this host currently has runtimes but no SDK**

Run from the repository root:

```powershell
New-Item -ItemType Directory -Force -Path '..\..\work\tooling' | Out-Null
curl.exe -L 'https://dot.net/v1/dotnet-install.ps1' -o '..\..\work\tooling\dotnet-install.ps1'
pwsh -NoProfile -File '..\..\work\tooling\dotnet-install.ps1' -Channel 8.0 -InstallDir '..\..\work\tooling\dotnet' -NoPath
..\..\work\tooling\dotnet\dotnet.exe --info
```

Expected: an 8.0 SDK is listed under `..\..\work\tooling\dotnet`; no system-wide PATH or registry value changes.

- [ ] **Step 2: Create the solution and project files**

Use `apply_patch` to create `Directory.Build.props`:

```xml
<Project>
  <PropertyGroup>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <LangVersion>12.0</LangVersion>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
</Project>
```

Create the application project with `TargetFramework=net8.0-windows`, `UseWindowsForms=true`, `PlatformTarget=x64`, `OutputType=WinExe`, and:

```xml
<ItemGroup>
  <PackageReference Include="HidSharp" Version="2.6.4" />
</ItemGroup>
```

Create the test project targeting `net8.0-windows` with a project reference to the app and:

```xml
<ItemGroup>
  <PackageReference Include="Microsoft.NET.Test.Sdk" Version="18.8.1" />
  <PackageReference Include="MSTest.TestAdapter" Version="4.3.3" />
  <PackageReference Include="MSTest.TestFramework" Version="4.3.3" />
</ItemGroup>
```

Create `.gitignore` with `bin/`, `obj/`, `artifacts/`, `TestResults/`, `*.user`, and `*.pdb`. Then run:

```powershell
..\..\work\tooling\dotnet\dotnet.exe new sln --name G15Backlight
..\..\work\tooling\dotnet\dotnet.exe sln add src\G15Backlight\G15Backlight.csproj
..\..\work\tooling\dotnet\dotnet.exe sln add tests\G15Backlight.Tests\G15Backlight.Tests.csproj
```

Create a test-only `TemporaryDirectory` implementing `IDisposable`. `TemporaryDirectory.Create()` must create a unique directory below `Path.GetTempPath()`, expose it through `Path`, and delete only that exact directory recursively from `Dispose` after verifying it still starts with the normalized system temporary path.

- [ ] **Step 3: Write failing model tests**

Add tests that require four zone colors and reject an invalid brightness:

```csharp
[TestClass]
public sealed class BacklightSettingsTests
{
    [TestMethod]
    public void DefaultSettings_AreValidAndSafe()
    {
        var settings = BacklightSettings.CreateDefault();

        Assert.IsTrue(settings.IsValid());
        Assert.AreEqual(4, settings.ZoneColors.Length);
        Assert.AreEqual(30, settings.BrightnessPercent);
    }

    [TestMethod]
    public void IsValid_RejectsBrightnessAboveOneHundred()
    {
        var settings = BacklightSettings.CreateDefault() with { BrightnessPercent = 101 };

        Assert.IsFalse(settings.IsValid());
    }

    [TestMethod]
    public void IsValid_RejectsAnyZoneCountOtherThanFour()
    {
        var settings = BacklightSettings.CreateDefault() with
        {
            ZoneColors = [new RgbColor(1, 2, 3)]
        };

        Assert.IsFalse(settings.IsValid());
    }
}
```

- [ ] **Step 4: Run the focused tests and confirm the expected failure**

Run:

```powershell
..\..\work\tooling\dotnet\dotnet.exe test tests\G15Backlight.Tests\G15Backlight.Tests.csproj --filter BacklightSettingsTests
```

Expected: compile failure because the model types do not exist.

- [ ] **Step 5: Implement the minimal validated model**

Use an enum with `Uniform` and `PerZone`. Implement:

```csharp
public readonly record struct RgbColor(byte Red, byte Green, byte Blue)
{
    public string ToHex() => $"#{Red:X2}{Green:X2}{Blue:X2}";
}

public sealed record BacklightSettings
{
    public const int CurrentVersion = 1;
    public int Version { get; init; } = CurrentVersion;
    public bool IsEnabled { get; init; } = true;
    public LightingMode Mode { get; init; } = LightingMode.Uniform;
    public RgbColor UniformColor { get; init; } = new(0, 120, 255);
    public RgbColor[] ZoneColors { get; init; } =
    [
        new(0, 120, 255), new(0, 120, 255),
        new(0, 120, 255), new(0, 120, 255)
    ];
    public int BrightnessPercent { get; init; } = 30;

    public static BacklightSettings CreateDefault() => new();

    public bool IsValid() =>
        Version == CurrentVersion &&
        Enum.IsDefined(Mode) &&
        ZoneColors is { Length: 4 } &&
        BrightnessPercent is >= 0 and <= 100;
}
```

- [ ] **Step 6: Run all tests and commit**

Run:

```powershell
..\..\work\tooling\dotnet\dotnet.exe test G15Backlight.sln
git add .gitignore Directory.Build.props G15Backlight.sln src tests
git commit -m "build: bootstrap G15 backlight solution"
```

Expected: all model tests pass.

### Task 2: Encode the two whitelisted AlienFX HID reports

**Files:**
- Create: `src/G15Backlight/Protocol/AlienFxPacketEncoder.cs`
- Create: `src/G15Backlight/Protocol/HidFeatureReportCodec.cs`
- Create: `tests/G15Backlight.Tests/Protocol/AlienFxPacketEncoderTests.cs`

**Interfaces:**
- Consumes: `RgbColor`.
- Produces: `AlienFxPacketEncoder.BuildSetColor(RgbColor, IReadOnlyList<byte>)` and `BuildBrightness(int, IReadOnlyList<byte>)`, each returning a validated 33-byte payload; `HidFeatureReportCodec.Wrap` / `Unwrap` for the 34-byte Feature Report boundary.

- [ ] **Step 1: Write exact-byte failing tests**

```csharp
[TestClass]
public sealed class AlienFxPacketEncoderTests
{
    [TestMethod]
    public void BuildSetColor_EncodesAllFourZones()
    {
        var report = AlienFxPacketEncoder.BuildSetColor(
            new RgbColor(0x11, 0x22, 0x33), [0, 1, 2, 3]);

        CollectionAssert.AreEqual(
            new byte[] { 0x03, 0x27, 0x11, 0x22, 0x33, 0x00, 0x04, 0x00, 0x01, 0x02, 0x03 },
            report[..11]);
        Assert.AreEqual(33, report.Length);
        Assert.IsTrue(report[11..].All(value => value == 0));
    }

    [TestMethod]
    public void BuildBrightness_ConvertsTwentyFivePercentToSeventyFivePercentDimming()
    {
        var report = AlienFxPacketEncoder.BuildBrightness(25, [0, 1, 2, 3]);

        CollectionAssert.AreEqual(
            new byte[] { 0x03, 0x26, 75, 0x00, 0x04, 0x00, 0x01, 0x02, 0x03 },
            report[..9]);
    }

    [DataTestMethod]
    [DataRow(-1)]
    [DataRow(101)]
    public void BuildBrightness_RejectsOutOfRangeValues(int brightness)
    {
        Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => AlienFxPacketEncoder.BuildBrightness(brightness, [0]));
    }

    [TestMethod]
    public void BuildSetColor_RejectsUnknownOrDuplicateZones()
    {
        Assert.ThrowsException<ArgumentException>(
            () => AlienFxPacketEncoder.BuildSetColor(new RgbColor(1, 2, 3), [0, 4]));
        Assert.ThrowsException<ArgumentException>(
            () => AlienFxPacketEncoder.BuildSetColor(new RgbColor(1, 2, 3), [1, 1]));
    }

    [TestMethod]
    public void FeatureReportCodec_AddsAndRemovesZeroReportId()
    {
        var payload = AlienFxPacketEncoder.BuildBrightness(50, [0, 1, 2, 3]);

        var featureReport = HidFeatureReportCodec.Wrap(payload);
        var roundTrip = HidFeatureReportCodec.Unwrap(featureReport);

        Assert.AreEqual(34, featureReport.Length);
        Assert.AreEqual(0x00, featureReport[0]);
        CollectionAssert.AreEqual(payload, roundTrip);
    }
}
```

- [ ] **Step 2: Run the focused tests and confirm failure**

Run:

```powershell
..\..\work\tooling\dotnet\dotnet.exe test G15Backlight.sln --filter AlienFxPacketEncoderTests
```

Expected: compile failure because `AlienFxPacketEncoder` does not exist.

- [ ] **Step 3: Implement only color and brightness report builders**

```csharp
public static class AlienFxPacketEncoder
{
    public const int ReportLength = 33;
    private static readonly HashSet<byte> AllowedZones = [0, 1, 2, 3];

    public static byte[] BuildSetColor(RgbColor color, IReadOnlyList<byte> zones)
    {
        ValidateZones(zones);
        var report = NewReport(0x27);
        report[2] = color.Red;
        report[3] = color.Green;
        report[4] = color.Blue;
        WriteCount(report, 5, zones.Count);
        CopyZones(report, 7, zones);
        return report;
    }

    public static byte[] BuildBrightness(int brightnessPercent, IReadOnlyList<byte> zones)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(brightnessPercent, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(brightnessPercent, 100);
        ValidateZones(zones);
        var report = NewReport(0x26);
        report[2] = checked((byte)(100 - brightnessPercent));
        WriteCount(report, 3, zones.Count);
        CopyZones(report, 5, zones);
        return report;
    }

    private static byte[] NewReport(byte command)
    {
        var report = new byte[ReportLength];
        report[0] = 0x03;
        report[1] = command;
        return report;
    }

    private static void ValidateZones(IReadOnlyList<byte> zones)
    {
        if (zones.Count is < 1 or > 4 ||
            zones.Any(zone => !AllowedZones.Contains(zone)) ||
            zones.Distinct().Count() != zones.Count)
        {
            throw new ArgumentException("Zones must be unique values from 0 through 3.", nameof(zones));
        }
    }

    private static void WriteCount(byte[] report, int offset, int count)
    {
        report[offset] = 0;
        report[offset + 1] = checked((byte)count);
    }

    private static void CopyZones(byte[] report, int offset, IReadOnlyList<byte> zones)
    {
        for (var index = 0; index < zones.Count; index++)
        {
            report[offset + index] = zones[index];
        }
    }
}
```

Implement `HidFeatureReportCodec.Wrap(byte[] protocolPayload)` to require exactly 33 bytes beginning with `0x03` and return a new 34-byte array with `0x00` at index zero. Implement `Unwrap(byte[] featureReport)` to require exactly 34 bytes with `0x00` at index zero and return a new 33-byte array copied from index one. Neither method accepts or returns the caller's original mutable array.

- [ ] **Step 4: Run tests and commit**

```powershell
..\..\work\tooling\dotnet\dotnet.exe test G15Backlight.sln
git add src/G15Backlight/Protocol tests/G15Backlight.Tests/Protocol
git commit -m "feat: encode safe AlienFX color and brightness reports"
```

Expected: all tests pass and the encoder exposes no generic command method.

### Task 3: Add exact HID discovery, bounded Feature Report exchanges, and error mapping

**Files:**
- Create: `src/G15Backlight/Devices/DeviceErrorKind.cs`
- Create: `src/G15Backlight/Devices/BacklightDeviceException.cs`
- Create: `src/G15Backlight/Devices/HidEndpoint.cs`
- Create: `src/G15Backlight/Devices/IHidGateway.cs`
- Create: `src/G15Backlight/Devices/HidSharpGateway.cs`
- Create: `src/G15Backlight/Devices/IBacklightDevice.cs`
- Create: `src/G15Backlight/Devices/G15HidBacklightDevice.cs`
- Create: `tests/G15Backlight.Tests/Devices/G15HidBacklightDeviceTests.cs`

**Interfaces:**
- Consumes: `BacklightSettings` and `AlienFxPacketEncoder`.
- Produces: `IBacklightDevice.Probe()` and `IBacklightDevice.ApplyAsync(BacklightSettings, CancellationToken)`.

- [ ] **Step 1: Define fakeable gateway contracts and failing device tests**

Use these contracts:

```csharp
public sealed record HidEndpoint(
    string DevicePath, int VendorId, int ProductId, int MaxFeatureReportLength);

public interface IHidSession : IDisposable
{
    byte[] Exchange(byte[] protocolPayload);
}

public interface IHidGateway
{
    IReadOnlyList<HidEndpoint> Enumerate(int vendorId, int productId);
    IHidSession Open(HidEndpoint endpoint);
}

public sealed record DeviceProbeResult(bool IsReady, DeviceErrorKind? Error, string UserMessage);

public interface IBacklightDevice
{
    DeviceProbeResult Probe();
    Task ApplyAsync(BacklightSettings settings, CancellationToken cancellationToken = default);
}
```

Define `DeviceErrorKind` with exactly `NotFound`, `MultipleDevices`, `IncompatibleReportLength`, `AccessDenied`, `BusyOrAccessDenied`, `TransferFailed`, and `InvalidResponse`. `BacklightDeviceException` has a read-only `DeviceErrorKind Kind` and the constructor `BacklightDeviceException(DeviceErrorKind kind, string userMessage, Exception? innerException = null)`.

Write tests with a local fake gateway and session that verify:

```csharp
[TestMethod]
public async Task ApplyAsync_PerZone_ExchangesFourColorsThenBrightness()
{
    var gateway = FakeHidGateway.WithOneEndpoint(featureReportLength: 34);
    var device = new G15HidBacklightDevice(gateway);
    var settings = BacklightSettings.CreateDefault() with
    {
        Mode = LightingMode.PerZone,
        ZoneColors =
        [
            new(1, 2, 3), new(4, 5, 6),
            new(7, 8, 9), new(10, 11, 12)
        ],
        BrightnessPercent = 40
    };

    await device.ApplyAsync(settings);

    Assert.AreEqual(5, gateway.Session.Requests.Count);
    CollectionAssert.AreEqual(new byte[] { 0x03, 0x27, 1, 2, 3, 0, 1, 0 },
        gateway.Session.Requests[0][..8]);
    Assert.AreEqual(0x26, gateway.Session.Requests[4][1]);
}

[TestMethod]
public void Probe_RejectsMultipleMatchingDevices()
{
    var device = new G15HidBacklightDevice(FakeHidGateway.WithEndpointCount(2));

    var result = device.Probe();

    Assert.IsFalse(result.IsReady);
    Assert.AreEqual(DeviceErrorKind.MultipleDevices, result.Error);
}

[TestMethod]
public void Probe_RejectsUnexpectedReportLength()
{
    var device = new G15HidBacklightDevice(FakeHidGateway.WithOneEndpoint(65));

    var result = device.Probe();

    Assert.AreEqual(DeviceErrorKind.IncompatibleReportLength, result.Error);
}

[TestMethod]
public async Task ApplyAsync_RejectsInvalidControllerResponse()
{
    var gateway = FakeHidGateway.WithOneEndpoint(34);
    gateway.Session.ResponseFactory = _ => new byte[33];
    var device = new G15HidBacklightDevice(gateway);

    var error = await Assert.ThrowsExceptionAsync<BacklightDeviceException>(
        () => device.ApplyAsync(BacklightSettings.CreateDefault()));

    Assert.AreEqual(DeviceErrorKind.InvalidResponse, error.Kind);
}
```

Use `WithOneEndpoint(34)` in the successful and response tests. The same test file defines `FakeHidGateway : IHidGateway` with static factories `WithOneEndpoint(int featureReportLength)` and `WithEndpointCount(int count)` plus a public `FakeHidSession Session`. `FakeHidSession : IHidSession` exposes `List<byte[]> Requests`, `Func<byte[], byte[]> ResponseFactory`, and nullable `int ThrowOnExchangeCall`; its `Exchange` stores a copy, increments a call counter, throws `IOException` on `ThrowOnExchangeCall`, and otherwise returns `ResponseFactory(request)`. The default response is 33 zeroed bytes with byte zero set to `0x03` so it is valid but differs from the request. Add a per-zone test with `ThrowOnExchangeCall = 5` to prove four successful color exchanges followed by a failed dimming transfer raises `TransferFailed`.

- [ ] **Step 2: Run device tests and confirm failure**

```powershell
..\..\work\tooling\dotnet\dotnet.exe test G15Backlight.sln --filter G15HidBacklightDeviceTests
```

Expected: compile failure for the missing device types.

- [ ] **Step 3: Implement the whitelist-only device**

Use constants `VendorId = 0x187C`, `ProductId = 0x0550`, and `AllZones = [0, 1, 2, 3]`. `Probe` must return NotFound for zero endpoints, MultipleDevices for more than one, and IncompatibleReportLength unless the single endpoint reports a maximum Feature Report length of 34.

`ApplyAsync` must re-run `Probe`, create either one uniform color payload or four per-zone payloads, append one brightness payload, open exactly one session, and validate every response:

```csharp
var brightness = settings.IsEnabled ? settings.BrightnessPercent : 0;
reports.Add(AlienFxPacketEncoder.BuildBrightness(brightness, AllZones));

using var session = _gateway.Open(endpoint);
foreach (var report in reports)
{
    cancellationToken.ThrowIfCancellationRequested();
    var response = session.Exchange(report);
    if (response.Length != AlienFxPacketEncoder.ReportLength ||
        response[0] != 0x03 ||
        response.SequenceEqual(report))
    {
        throw new BacklightDeviceException(
            DeviceErrorKind.InvalidResponse,
            "键盘灯控制器返回了无效响应。");
    }
}
```

Map missing, ambiguous, incompatible, access denied, busy, Feature Report transfer failure, and invalid response to Chinese user messages. Do not include the device path in any user-facing exception.

- [ ] **Step 4: Implement the HidSharp adapter**

`HidSharpGateway.Enumerate` uses:

```csharp
DeviceList.Local
    .GetHidDevices(vendorId, productId)
    .Select(device => new HidEndpoint(
        device.DevicePath,
        device.VendorID,
        device.ProductID,
        device.GetMaxFeatureReportLength()))
    .ToArray();
```

`Open` resolves the exact device path again, calls `TryOpen`, and returns an `IHidSession`. `Exchange` calls `HidFeatureReportCodec.Wrap`, passes the 34-byte request to `HidStream.SetFeature`, waits 60 milliseconds, initializes a 34-byte response with `response[0] = 0x00`, calls `HidStream.GetFeature(response)`, and returns `HidFeatureReportCodec.Unwrap(response)`. Convert `UnauthorizedAccessException` to AccessDenied and `IOException` / a false `TryOpen` result to BusyOrAccessDenied or TransferFailed according to whether the session was opened. Do not call `Write`, `Read`, send any other command, or use a driver-management API.

- [ ] **Step 5: Run tests and commit**

```powershell
..\..\work\tooling\dotnet\dotnet.exe test G15Backlight.sln
git add src/G15Backlight/Devices tests/G15Backlight.Tests/Devices
git commit -m "feat: add exact G15 HID device adapter"
```

Expected: all tests pass without opening real hardware.

### Task 4: Persist only valid successful settings and write privacy-safe rolling logs

**Files:**
- Create: `src/G15Backlight/Persistence/ISettingsStore.cs`
- Create: `src/G15Backlight/Persistence/SettingsLoadResult.cs`
- Create: `src/G15Backlight/Persistence/JsonSettingsStore.cs`
- Create: `src/G15Backlight/Logging/IAppLogger.cs`
- Create: `src/G15Backlight/Logging/RollingFileLogger.cs`
- Create: `tests/G15Backlight.Tests/Persistence/JsonSettingsStoreTests.cs`
- Create: `tests/G15Backlight.Tests/Logging/RollingFileLoggerTests.cs`

**Interfaces:**
- Consumes: `BacklightSettings`.
- Produces: `ISettingsStore.LoadAsync` / `SaveAsync` and `IAppLogger.Info` / `Error` for the coordinator.

- [ ] **Step 1: Write failing persistence tests**

Use:

```csharp
public sealed record SettingsLoadResult(
    BacklightSettings Settings,
    bool HasPersistedSettings,
    string? Warning);

public interface ISettingsStore
{
    Task<SettingsLoadResult> LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(BacklightSettings settings, CancellationToken cancellationToken = default);
}
```

Tests must cover:

```csharp
[TestMethod]
public async Task LoadAsync_MissingFile_ReturnsDefaultsWithoutPersistedFlag()
{
    using var directory = TemporaryDirectory.Create();
    var store = new JsonSettingsStore(Path.Combine(directory.Path, "settings.json"));

    var result = await store.LoadAsync();

    Assert.IsFalse(result.HasPersistedSettings);
    Assert.IsTrue(result.Settings.IsValid());
}

[TestMethod]
public async Task LoadAsync_InvalidJson_ReturnsDefaultsAndKeepsOriginalFile()
{
    using var directory = TemporaryDirectory.Create();
    var settingsPath = Path.Combine(directory.Path, "settings.json");
    await File.WriteAllTextAsync(settingsPath, "{not-json");
    var store = new JsonSettingsStore(settingsPath);

    var result = await store.LoadAsync();

    Assert.IsFalse(result.HasPersistedSettings);
    Assert.IsNotNull(result.Warning);
    Assert.AreEqual("{not-json", await File.ReadAllTextAsync(settingsPath));
}

[TestMethod]
public async Task SaveAsync_ReplacesFileAndLeavesNoTemporaryFile()
{
    using var directory = TemporaryDirectory.Create();
    var settingsPath = Path.Combine(directory.Path, "settings.json");
    var store = new JsonSettingsStore(settingsPath);

    await store.SaveAsync(BacklightSettings.CreateDefault());

    Assert.IsTrue(File.Exists(settingsPath));
    Assert.AreEqual(0, Directory.GetFiles(directory.Path, "*.tmp").Length);
}
```

- [ ] **Step 2: Run persistence tests and confirm failure**

```powershell
..\..\work\tooling\dotnet\dotnet.exe test G15Backlight.sln --filter JsonSettingsStoreTests
```

Expected: compile failure because persistence types do not exist.

- [ ] **Step 3: Implement atomic JSON persistence**

Serialize with `JsonSerializerOptions { WriteIndented = true }`. On load, return defaults with `HasPersistedSettings=false` for missing, malformed, wrong-version, wrong-zone-count, or out-of-range brightness data. On save, reject invalid settings, create the directory, write `settings.json.<GUID>.tmp` in the same directory, then call `File.Move(tempPath, settingsPath, true)`. Delete only that exact temporary file in `finally`.

- [ ] **Step 4: Write failing logger tests and implement bounded logging**

Define:

```csharp
public interface IAppLogger
{
    void Info(string eventName);
    void Error(string eventName, Exception exception);
}
```

Tests must verify a 1 MiB file rotates to `app.1.log`, at most three historical files remain, and `Error` writes only timestamp, event name, exception type, and HRESULT. It must not write `exception.Message`, `Environment.UserName`, device paths, or stack traces.

Implement `RollingFileLogger` under `%LocalAppData%\G15Backlight\logs` with a process-local lock and rotation `app.2.log -> app.3.log`, `app.1.log -> app.2.log`, `app.log -> app.1.log`.

- [ ] **Step 5: Run all tests and commit**

```powershell
..\..\work\tooling\dotnet\dotnet.exe test G15Backlight.sln
git add src/G15Backlight/Persistence src/G15Backlight/Logging tests/G15Backlight.Tests/Persistence tests/G15Backlight.Tests/Logging
git commit -m "feat: add safe settings storage and bounded logging"
```

Expected: all tests pass; no test touches the real LocalAppData directory.

### Task 5: Coordinate startup, apply, persistence, and resume without concurrent writes

**Files:**
- Create: `src/G15Backlight/Application/OperationResult.cs`
- Create: `src/G15Backlight/Application/IAsyncDelay.cs`
- Create: `src/G15Backlight/Application/SystemDelay.cs`
- Create: `src/G15Backlight/Application/BacklightCoordinator.cs`
- Create: `src/G15Backlight/Power/IPowerResumeMonitor.cs`
- Create: `src/G15Backlight/Power/PowerResumeMonitor.cs`
- Create: `tests/G15Backlight.Tests/Application/BacklightCoordinatorTests.cs`

**Interfaces:**
- Consumes: `IBacklightDevice`, `ISettingsStore`, and `IAppLogger`.
- Produces: `InitializeAsync`, `ApplyAsync`, and `RestoreAfterResumeAsync` for the UI; `IPowerResumeMonitor.Resumed` for Windows power notifications.

- [ ] **Step 1: Write failing coordinator tests**

Define `OperationResult(bool Success, string UserMessage)` with static factories `Successful(string)` and `Failed(string)`, and `InitializationResult(BacklightSettings Settings, bool DeviceReady, string UserMessage)` in `OperationResult.cs`. Define `IAsyncDelay.DelayAsync(TimeSpan, CancellationToken)`. Tests must verify:

```csharp
[TestMethod]
public async Task InitializeAsync_FirstLaunch_ProbesButDoesNotApply()
{
    var fixture = CoordinatorFixture.FirstLaunch();

    await fixture.Coordinator.InitializeAsync();

    Assert.AreEqual(1, fixture.Device.ProbeCount);
    Assert.AreEqual(0, fixture.Device.ApplyCount);
}

[TestMethod]
public async Task ApplyAsync_DimmingFailure_DoesNotSaveNewSettings()
{
    var fixture = CoordinatorFixture.WithDeviceFailure(DeviceErrorKind.TransferFailed);

    var result = await fixture.Coordinator.ApplyAsync(
        BacklightSettings.CreateDefault() with { BrightnessPercent = 55 });

    Assert.IsFalse(result.Success);
    Assert.AreEqual(0, fixture.Store.SaveCount);
}

[TestMethod]
public async Task RestoreAfterResumeAsync_CoalescesRepeatedNotifications()
{
    var fixture = CoordinatorFixture.WithPersistedSettings();
    await fixture.Coordinator.InitializeAsync();
    fixture.Device.ResetCounts();

    var first = fixture.Coordinator.RestoreAfterResumeAsync();
    var second = fixture.Coordinator.RestoreAfterResumeAsync();
    fixture.Delay.Release();
    await Task.WhenAll(first, second);

    Assert.AreEqual(1, fixture.Device.ApplyCount);
    Assert.AreEqual(1, fixture.Device.MaximumConcurrentApplyCount);
}

[TestMethod]
public async Task ApplyAsync_SavesOnlyAfterHardwareCompletes()
{
    var fixture = CoordinatorFixture.WithBlockedDevice();
    var pending = fixture.Coordinator.ApplyAsync(BacklightSettings.CreateDefault());

    Assert.AreEqual(0, fixture.Store.SaveCount);
    fixture.Device.Release();
    await pending;
    Assert.AreEqual(1, fixture.Store.SaveCount);
}
```

The test file defines `CoordinatorFixture` with factories `FirstLaunch()`, `WithDeviceFailure(DeviceErrorKind)`, `WithPersistedSettings()`, and `WithBlockedDevice()`. It exposes `BacklightCoordinator Coordinator`, `FakeBacklightDevice Device`, `FakeSettingsStore Store`, and `ControllableDelay Delay`. The fake device counts active calls with `Interlocked`, the fake store records saves in memory, and `ControllableDelay.Release()` completes a `TaskCompletionSource` created with `RunContinuationsAsynchronously`.

- [ ] **Step 2: Run coordinator tests and confirm failure**

```powershell
..\..\work\tooling\dotnet\dotnet.exe test G15Backlight.sln --filter BacklightCoordinatorTests
```

Expected: compile failure because coordinator types do not exist.

- [ ] **Step 3: Implement serialized operations and one-shot resume delay**

`BacklightCoordinator` owns `SemaphoreSlim(1, 1)`, the last successful settings, a `bool` indicating whether such settings exist, and an `int` resume-pending flag.

`InitializeAsync` returns `InitializationResult`, loads settings, probes the device, and applies only when `HasPersistedSettings` is true. `ApplyAsync` validates settings, waits for the gate, applies hardware, saves settings, updates the in-memory last successful value, and releases the gate in `finally`. Exceptions map to concise Chinese `OperationResult` values and privacy-safe event names. `BacklightCoordinator` implements `IDisposable` and disposes only its semaphore.

`RestoreAfterResumeAsync` uses:

```csharp
if (Interlocked.Exchange(ref _resumePending, 1) != 0)
{
    return OperationResult.Successful("恢复操作已排队。");
}

try
{
    await _delay.DelayAsync(TimeSpan.FromMilliseconds(1500), cancellationToken);
    return await RestoreLastSuccessfulUnderGateAsync(cancellationToken);
}
finally
{
    Volatile.Write(ref _resumePending, 0);
}
```

The delay permits Windows to re-enumerate USB HID after resume. There is one attempt and no retry loop.

- [ ] **Step 4: Implement the Windows power event adapter**

`PowerResumeMonitor` subscribes to `Microsoft.Win32.SystemEvents.PowerModeChanged`, raises `Resumed` only for `PowerModes.Resume`, and unsubscribes in `Dispose`. It does not itself access hardware.

`IPowerResumeMonitor : IDisposable` exposes only `event EventHandler? Resumed`. `MainForm` owns both the monitor and coordinator lifetimes and disposes them exactly once.

- [ ] **Step 5: Run all tests and commit**

```powershell
..\..\work\tooling\dotnet\dotnet.exe test G15Backlight.sln
git add src/G15Backlight/Application src/G15Backlight/Power tests/G15Backlight.Tests/Application
git commit -m "feat: coordinate safe apply and resume restoration"
```

Expected: all tests pass and the fake device records no overlapping writes.

### Task 6: Build the Chinese WinForms interface and application composition

**Files:**
- Create: `src/G15Backlight/UI/UiState.cs`
- Create: `src/G15Backlight/UI/UiStateMapper.cs`
- Create: `src/G15Backlight/UI/MainForm.cs`
- Create: `src/G15Backlight/UI/MainForm.Layout.cs`
- Create: `src/G15Backlight/Program.cs`
- Create: `tests/G15Backlight.Tests/UI/UiStateMapperTests.cs`

**Interfaces:**
- Consumes: `BacklightCoordinator` and `IPowerResumeMonitor`.
- Produces: a non-admin Windows Forms application with overall/per-zone color selection, switch, brightness, apply, and status.

- [ ] **Step 1: Write failing UI-state mapping tests**

```csharp
[TestClass]
public sealed class UiStateMapperTests
{
    [TestMethod]
    public void ToSettings_PerZone_PreservesVisualLeftToRightOrder()
    {
        var state = new UiState(
            true,
            LightingMode.PerZone,
            new RgbColor(9, 9, 9),
            [new(1, 0, 0), new(2, 0, 0), new(3, 0, 0), new(4, 0, 0)],
            60);

        var settings = UiStateMapper.ToSettings(state);

        CollectionAssert.AreEqual(
            new byte[] { 1, 2, 3, 4 },
            settings.ZoneColors.Select(color => color.Red).ToArray());
    }

    [TestMethod]
    public void ToSettings_Disabled_PreservesSelectedBrightness()
    {
        var state = new UiState(
            false,
            LightingMode.Uniform,
            new RgbColor(1, 2, 3),
            [new(1, 2, 3), new(1, 2, 3), new(1, 2, 3), new(1, 2, 3)],
            70);

        var settings = UiStateMapper.ToSettings(state);

        Assert.IsFalse(settings.IsEnabled);
        Assert.AreEqual(70, settings.BrightnessPercent);
    }
}
```

- [ ] **Step 2: Run the UI mapping tests and confirm failure**

```powershell
..\..\work\tooling\dotnet\dotnet.exe test G15Backlight.sln --filter UiStateMapperTests
```

Expected: compile failure because UI-state types do not exist.

- [ ] **Step 3: Implement `UiState` and `UiStateMapper`**

`UiState` mirrors the controls and `ToSettings` creates a version-1 `BacklightSettings` after verifying exactly four zone colors and brightness 0 through 100. Add `FromSettings` so the form can render loaded/default settings without reimplementing mapping logic.

- [ ] **Step 4: Build the window in two partial files**

`MainForm.Layout.cs` creates a fixed-size, DPI-aware window using `TableLayoutPanel`. Use these Chinese labels exactly:

- Title: `G15 键盘背光`
- Device state: `正在检测键盘灯控制器…`
- Master switch: `开启背光`
- Modes: `整体颜色` and `四区颜色`
- Zones: `左侧`, `中左`, `中右`, `右侧`
- Brightness: `亮度`
- Action: `应用`

Each color button opens `ColorDialog` and updates its own background color. The four zone buttons are ordered left-to-right in one row. Disabling the master switch leaves color and brightness selections visible and unchanged.

`MainForm.cs`:

- calls `InitializeAsync` once from `OnShown`;
- renders defaults or persisted settings returned by the coordinator;
- disables Apply while an operation is pending;
- calls `UiStateMapper.ToSettings` and `ApplyAsync` on click;
- displays success in green and actionable errors in dark red;
- subscribes to `IPowerResumeMonitor.Resumed` and invokes `RestoreAfterResumeAsync` through `BeginInvoke`;
- disposes the monitor and coordinator on close;
- contains no HID, JSON, or filesystem code.

- [ ] **Step 5: Compose dependencies without elevation**

`Program.cs` uses:

```csharp
[STAThread]
private static void Main()
{
    ApplicationConfiguration.Initialize();
    var appData = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "G15Backlight");
    var logger = new RollingFileLogger(Path.Combine(appData, "logs"));
    var store = new JsonSettingsStore(Path.Combine(appData, "settings.json"));
    var gateway = new HidSharpGateway();
    var device = new G15HidBacklightDevice(gateway);
    var coordinator = new BacklightCoordinator(
        device, store, logger, new SystemDelay());
    var monitor = new PowerResumeMonitor();
    Application.Run(new MainForm(coordinator, monitor));
}
```

Do not add an application manifest requiring administrator privileges.

- [ ] **Step 6: Run automated tests, build, and perform a no-write first-launch UI smoke test**

Before launching, resolve `%LocalAppData%\G15Backlight\settings.json` with `[Environment]::GetFolderPath('LocalApplicationData')`. If that exact file exists, skip the first-launch UI smoke test rather than moving or deleting it. If it does not exist, launch the app, confirm it reports the device state without changing the keyboard lighting, and close it. The automated first-launch test remains the authoritative no-write check.

Run:

```powershell
..\..\work\tooling\dotnet\dotnet.exe test G15Backlight.sln
..\..\work\tooling\dotnet\dotnet.exe build G15Backlight.sln -c Release
```

Expected: zero warnings, zero errors, and all tests pass.

- [ ] **Step 7: Commit**

```powershell
git add src/G15Backlight/UI src/G15Backlight/Program.cs tests/G15Backlight.Tests/UI
git commit -m "feat: add G15 backlight Windows interface"
```

### Task 7: Document, package, and verify on the target G15

**Files:**
- Create: `README.zh-CN.md`
- Create: `LICENSE`
- Create: `THIRD-PARTY-NOTICES.md`
- Create: `artifacts/publish/G15Backlight.exe`
- Create: `artifacts/G15Backlight-source.zip`

**Interfaces:**
- Consumes: the complete application and tests.
- Produces: the user-facing executable, source archive, operating instructions, and verification record.

- [ ] **Step 1: Add licensing and notices**

Add the complete GPL-3.0 license text to `LICENSE`. `THIRD-PARTY-NOTICES.md` must credit:

- HidSharp 2.6.4, Apache-2.0;
- `cemkaya-mpi/Dell-G-Series-Controller`, GPL-3.0, as an Alienware ELC protocol reference;
- `CalcProgrammer1/OpenRGB` Alienware Controller, GPL-2.0-or-later, as an additional protocol reference.

Include source URLs and state that no upstream binary code is bundled except the NuGet-packaged HidSharp assembly folded into the published executable.

- [ ] **Step 2: Write the Chinese README**

Document:

- supported machine/controller: Dell G15 5511 with `187C:0550`;
- Windows 10 x64 and .NET 8 Desktop Runtime requirement;
- how to run, choose overall/four-zone colors, set brightness, apply, switch off/on, and restore after resume;
- settings and log locations below `%LocalAppData%\G15Backlight`;
- coexistence with TCC and the requirement to close AWCC/OpenRGB/AlienFX tools if the device is busy;
- exact error guidance for not found, multiple devices, incompatible Feature Report length, access denied/busy, transfer failure, and invalid controller response;
- uninstall procedure: close the program, remove its executable, and optionally remove only `%LocalAppData%\G15Backlight` after backing up settings;
- current non-goals from the spec.

- [ ] **Step 3: Run the full automated verification**

```powershell
..\..\work\tooling\dotnet\dotnet.exe test G15Backlight.sln -c Release
..\..\work\tooling\dotnet\dotnet.exe build G15Backlight.sln -c Release
git status --short
```

Expected: every test passes, the build has zero warnings/errors, and Git shows only the intended documentation changes before commit.

- [ ] **Step 4: Publish the single-file executable**

```powershell
..\..\work\tooling\dotnet\dotnet.exe publish src\G15Backlight\G15Backlight.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o artifacts\publish
Get-ChildItem -LiteralPath artifacts\publish
```

Expected: `G15Backlight.exe` is present; no PDB is present. If framework-dependent single-file publishing emits a required runtime metadata file, keep that file beside the executable and correct the README instead of deleting it.

- [ ] **Step 5: Perform staged target-hardware verification**

With TCC allowed to remain running and all other RGB-control programs closed:

1. Launch `artifacts\publish\G15Backlight.exe` as the normal user.
2. Confirm the status reports exactly one compatible `187C:0550` controller and no elevation prompt.
3. Apply uniform blue `#0000FF` at 10% brightness and confirm the write succeeds.
4. Apply four-zone colors `#FF0000`, `#00FF00`, `#0000FF`, `#FFFFFF` at 10% and ask the user to confirm the physical left-to-right order.
5. Test 0%, 50%, and 100% brightness.
6. Switch off, then on, and confirm the prior colors and selected brightness return.
7. Close and reopen the app; confirm the successful saved setting is restored.
8. Do not programmatically suspend the computer. Leave sleep/resume verification for the user at a convenient time.

Stop hardware testing immediately on an unexpected zone, flicker pattern, device disconnect, or non-whitelisted device status. Preserve the logs and investigate before any further write.

- [ ] **Step 6: Build the source archive and commit**

Create `artifacts/G15Backlight-source.zip` from the committed tree. `git archive` includes tracked source, tests, docs, license, notices, and project files while inherently excluding `.git`, `bin`, `obj`, release output, and user data.

```powershell
git add README.zh-CN.md LICENSE THIRD-PARTY-NOTICES.md
git commit -m "docs: add usage licensing and release notes"
New-Item -ItemType Directory -Force -Path artifacts | Out-Null
git archive --format=zip --output=artifacts/G15Backlight-source.zip HEAD
git status --short --branch
```

Expected: the repository is clean except for ignored release artifacts.

- [ ] **Step 7: Final verification report**

Record the exact `dotnet test` result, release build result, published file list and hashes, local controller detection, HID Feature Report exchange results, and which physical observations still require the user. Do not claim sleep/resume or visible zone order passed until the user confirms them.
