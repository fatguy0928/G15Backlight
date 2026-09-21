# G15 Backlight

G15 Backlight 是一款面向 Dell G15 5511 四区 RGB 键盘的轻量级 Windows 背光控制程序。它通过系统 HID 接口直接设置静态颜色和亮度，不依赖 Alienware Command Center（AWCC），并可与 Thermal Control Center（TCC）独立共存。

本项目是非官方社区软件，与 Dell、Alienware 或相关开源项目不存在隶属、认可或赞助关系。

## 支持范围

- 电脑型号：Dell G15 5511；
- 灯光控制器：USB VID `187C`、PID `0550`；
- 键盘类型：四区 RGB 键盘；
- 操作系统：Windows 10 x64；
- 运行环境：Microsoft .NET 8 Desktop Runtime x64；
- 权限：普通用户权限，不需要管理员权限。

程序只接受唯一匹配的控制器，并验证已知的 34 字节报告布局。本机目标控制器报告为 `Feature=0 / Input=34 / Output=34`，程序会使用 Windows HID Output/Input 控制报告；如果同一控制器直接报告 `Feature=34`，则使用 Feature Report。其他长度组合会被拒绝。

[下载 .NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)

## 安全边界

程序只允许发送两种经过完整结构校验的静态命令：颜色 `0x27` 和亮度/衰减 `0x26`。它不会：

- 写入或擦除控制器固件；
- 重置控制器；
- 安装或替换设备驱动；
- 修改 BIOS、注册表或计划任务；
- 修改 TCC、AWCC、风扇、温控或功耗设置；
- 向不匹配的 HID 设备尝试写入。

如果出现异常灯区、异常闪烁或设备断开，请立即退出程序并保留日志，不要连续重试。

## 运行方法

1. 保持发布目录中的文件完整。
2. 关闭 AWCC、OpenRGB、AlienFX Tools 及其他可能控制键盘灯的程序；TCC 可以继续运行。
3. 双击 `G15Backlight.exe`。
4. 等待设备状态完成检测。

首次运行且没有有效设置文件时，程序只检测设备，不会自动修改当前灯光。程序仅在点击“应用”，或以后恢复一份曾成功应用并保存的设置时写入控制器。

## 基本操作

### 整体颜色

1. 保持“开启背光”选中。
2. 选择“整体颜色”。
3. 点击颜色按钮选择颜色。
4. 调整亮度。
5. 点击“应用”。

### 四区颜色

1. 选择“四区颜色”。
2. 按界面从左到右依次设置“左侧”“中左”“中右”“右侧”。
3. 调整亮度。
4. 点击“应用”。

### 关闭与重新开启

- 取消“开启背光”，再点击“应用”，可把硬件亮度设为 0%。
- 关闭背光不会清除已经选择的颜色和非零亮度。
- 重新选中“开启背光”并点击“应用”，会恢复当前选择的颜色和亮度。

只有颜色命令和亮度命令全部成功后，设置才会保存；中途失败不会覆盖最近一次成功设置。

## 启动与睡眠恢复

存在有效的已保存设置时，程序下次启动会恢复最近一次成功设置。

程序保持运行期间，Windows 从睡眠恢复后会等待约 1.5 秒，再重新应用最近一次成功设置。恢复失败时只显示错误，不会无限重试。

首次运行、设置文件不存在、JSON 残缺或设置无效时，程序显示安全默认值，但不会自动写入硬件。

## 设置与日志

设置文件：

`%LocalAppData%\G15Backlight\settings.json`

诊断日志：

`%LocalAppData%\G15Backlight\logs`

日志最多保留当前文件和三个历史文件，只记录时间、事件名、异常类型和 HRESULT，不记录异常消息、用户名、设备路径、序列号或堆栈。

## 与其他软件共存

- TCC 可继续用于散热和性能管理，本程序不会调用或修改 TCC。
- AWCC、OpenRGB、AlienFX Tools 等灯光软件可能争用同一 HID 控制器；使用本程序时应退出这些软件。
- 同一时间只运行一个键盘灯光控制程序。

## 故障排查

| 状态 | 含义 | 建议操作 |
|---|---|---|
| 未检测到受支持的控制器 | 没有发现唯一的 `187C:0550` | 确认电脑型号和四区 RGB 配置；在设备管理器中确认控制器存在；重启电脑后再试 |
| 检测到多个匹配控制器 | 枚举到多个匹配接口 | 不要继续写入；退出其他 RGB 工具并重启；保留日志 |
| 报告长度不兼容 | 报告布局不是 `Feature=34` 或目标机的 `0/34/34` | 不要绕过检查；保留日志和设备信息 |
| 当前用户无权访问 | Windows 拒绝打开控制器 | 退出其他 RGB 工具后以普通用户重试；不要安装通用 WinUSB 驱动 |
| 控制器被占用 | 其他程序持有控制器 | 完全退出 AWCC、OpenRGB、AlienFX Tools 等程序后重试 |
| HID 命令发送失败 | Output 或 Feature 命令没有成功发送 | 停止连续重试；确认设备仍正常后重试；保留日志 |
| HID 响应读取失败 | 命令可能已发送，但未能读取 Input 或 Feature 响应 | 先观察键盘当前状态，不要连续点击；保留日志 |
| 控制器响应无效 | 返回长度、Report ID、协议头或响应内容未通过校验 | 立即停止应用并退出程序；保留日志后排查 |
| 设置文件无效 | JSON 损坏、残缺或版本不受支持 | 程序不会自动写灯；先备份原文件，再决定是否重建 |
| 设置无法保存 | `%LocalAppData%` 写入失败 | 检查磁盘空间和目录权限；最近一次有效设置不会被覆盖 |

## 当前不支持

- 呼吸、渐变、彩虹等动态灯效；
- 接管 `Fn+F5` 或其他全局快捷键；
- 系统托盘、开机自启或后台服务；
- 风扇、温控和功耗控制；
- BIOS、ACPI 或控制器固件修改；
- 其他 RGB 设备控制；
- 安装、修复或模拟 AWCC 服务。

## 卸载

1. 退出 G15 Backlight。
2. 删除 `G15Backlight.exe` 及其发布目录。
3. 如需保留设置，先备份 `%LocalAppData%\G15Backlight\settings.json`。
4. 如需彻底清除本程序数据，只删除 `%LocalAppData%\G15Backlight`。

卸载本程序不需要删除 TCC、Dell 驱动或键盘设备。

## 从源码构建

需要 .NET 8 SDK：

```powershell
dotnet restore G15Backlight.sln --configfile NuGet.Config
dotnet test G15Backlight.sln -c Release --no-restore
dotnet build G15Backlight.sln -c Release --no-restore
dotnet publish src\G15Backlight\G15Backlight.csproj `
  -c Release -r win-x64 --self-contained false `
  -p:PublishSingleFile=true `
  -p:DebugType=None -p:DebugSymbols=false
```

自动测试使用模拟设备，不访问真实硬件。真机写入验证必须逐步进行，出现异常灯区、闪烁或设备断开时立即停止。

## 许可证与来源

本项目采用 GNU General Public License v3.0 only（SPDX：`GPL-3.0-only`），详见 `LICENSE`。

第三方依赖和协议参考来源见 `THIRD-PARTY-NOTICES.md`。
