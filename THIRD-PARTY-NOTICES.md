# Third-Party Notices

G15 Backlight 包含或参考了以下第三方项目。

Dell-G-Series-Controller、OpenRGB 和 T-Troll/alienfx-tools 仅用于核对 Alienware ELC/HID 协议行为及背光快捷键事件。本项目的 C# 实现经过重新组织并独立编写。

## Microsoft .NET 8 桌面运行时

自包含的 Windows x64 发行版捆绑 Microsoft.NETCore.App 和 Microsoft.WindowsDesktop.App。本次 v1.0.1 使用 8.0.31。发行 ZIP 的 `licenses` 目录附有运行时包提供的许可证与第三方声明。对应项目见 [dotnet/runtime](https://github.com/dotnet/runtime)、[dotnet/winforms](https://github.com/dotnet/winforms) 和 [dotnet/wpf](https://github.com/dotnet/wpf)。

## HidSharp 2.6.4

- 名称：HIDSharp
- 版本：2.6.4
- 作者：James F. Bellinger
- 许可证：Apache License 2.0（SPDX：`Apache-2.0`）
- NuGet：https://www.nuget.org/packages/HidSharp/2.6.4
- 源代码：https://github.com/IntergatedCircuits/HidSharp/tree/main-2.6
- 许可证：https://github.com/IntergatedCircuits/HidSharp/blob/main-2.6/LICENSE.txt

HidSharp 是本程序的运行时依赖。单文件发布会把 NuGet 提供的 HidSharp 程序集嵌入 `G15Backlight.exe`。本文件末尾附有 NuGet 包内 `LICENSE.txt` 的完整内容。

## Dell-G-Series-Controller

- 项目：`cemkaya-mpi/Dell-G-Series-Controller`
- 许可证：GNU General Public License v3（上游标注 `GPL-3.0`）
- 源代码：https://github.com/cemkaya-mpi/Dell-G-Series-Controller
- 协议参考：https://github.com/cemkaya-mpi/Dell-G-Series-Controller/blob/master/elc.py
- 临时动画编号参考：https://github.com/cemkaya-mpi/Dell-G-Series-Controller/blob/73846904c4d8b84136856f2d5aa70729114adfaa/elc_constants.py
- 许可证：https://github.com/cemkaya-mpi/Dell-G-Series-Controller/blob/master/LICENSE.md

用途：作为 Alienware ELC 颜色、亮度、灯区和报告布局的协议参考。本项目未捆绑或复制该项目的源代码或二进制文件。

开发版的临时动画开始编号 `0xFFFF`、结束编号 `0x00FF`，以及选择灯区 `0x23`、静态颜色动作 `0x24` 的顺序和固定参数，参考上述常量、[kmescher 的原始 AWCC 协议观察](https://github.com/trackmastersteve/alienfx/issues/41#issuecomment-465388185) 和 [作者发布的示例说明](https://github.com/trackmastersteve/alienfx/issues/41#issuecomment-473565491)。这些资料只作为协议事实来源；未复制、执行或捆绑附件源码。完整流程已在本机取得用户确认的整体绿色及随后四区颜色持续显示；其他操作仍按诊断记录分项验收。

## OpenRGB Alienware Controller

- 项目：OpenRGB
- 组件：Alienware Controller
- 组件许可证：GNU General Public License v2.0 or later（SPDX：`GPL-2.0-or-later`）
- 上游仓库：https://gitlab.com/CalcProgrammer1/OpenRGB
- 实现文件：https://gitlab.com/CalcProgrammer1/OpenRGB/-/blob/master/Controllers/AlienwareController/AlienwareController.cpp
- 头文件：https://gitlab.com/CalcProgrammer1/OpenRGB/-/blob/master/Controllers/AlienwareController/AlienwareController.h
- 项目许可证：https://gitlab.com/CalcProgrammer1/OpenRGB/-/blob/master/LICENSE

用途：作为 Dell G15 5511 平台 ID、四区顺序、34 字节报告缓冲区、Feature Report 兼容路径、控制命令与数据命令的响应规则、每包三个 COLOR/MORPH 动作的布局、呼吸序列，以及 SaveController 使用 0x0061 默认/启动槽位的协议参考。新增协议事实于 2026-10-02 核对上游 master；本机的断电保存仍须冷启动验收。本项目未捆绑或复制 OpenRGB 的源代码或二进制文件。

## AlienFX Tools

- 项目：`T-Troll/alienfx-tools`
- 作者归属：T-Troll；上游许可证版权声明为 `Copyright (c) 2020 Rik Lain`
- 许可证：MIT License（SPDX：`MIT`，以项目官方 `LICENSE` 为准）
- 上游仓库：https://github.com/T-Troll/alienfx-tools
- 参考版本：`52713b238066d1343a492018ded546ff751cfcd4`
- 协议实现：https://github.com/T-Troll/alienfx-tools/blob/52713b238066d1343a492018ded546ff751cfcd4/AlienFX-SDK/AlienFX_SDK/AlienFX_SDK.cpp
- 协议常量：https://github.com/T-Troll/alienfx-tools/blob/52713b238066d1343a492018ded546ff751cfcd4/AlienFX-SDK/AlienFX_SDK/alienfx-controls.h
- 快捷键参考：https://github.com/T-Troll/alienfx-tools/blob/52713b238066d1343a492018ded546ff751cfcd4/alienfx-gui/alienfx-gui.cpp
- 官方许可证：https://github.com/T-Troll/alienfx-tools/blob/52713b238066d1343a492018ded546ff751cfcd4/LICENSE

用途：核对 API_V4 的 Output/Input 报告通道、临时运行状态、直接颜色命令，以及 Windows `F18` 背光快捷键事件。本项目当前应用流程使用原始协议资料中的 `0x23/0x24` 静态动作与 `0x00FF` 结束编号，不使用上游 clear → direct-color → finish `0xFFFF` 路径，不能表述为对上游实现的完整复现。本项目只采用接口和协议事实，没有复制或捆绑该项目的源代码或二进制文件。运行态清除操作和控制器重置 `0x28` 均未开放。本机临时按键诊断已收到 `F18` 和 `Ctrl+Alt+F5` 事件；这不代表所有 Dell 型号的 Fn 按键映射相同，也不代替窗口内灯光切换验收。

## 商标与认可

Dell、Alienware 及相关名称是其各自权利人的商标。第三方项目名称仅用于说明兼容性、依赖关系和技术来源。本项目不代表这些权利人，也未获得其认可或赞助。

## HidSharp Apache License 2.0

HIDSharp
Copyright 2010-2025 James F. Bellinger <http://software.seekye.com/hidsharp>

Licensed under the Apache License, Version 2.0 (the "License");
you may not use this file except in compliance with the License.
You may obtain a copy of the License at

   http://www.apache.org/licenses/LICENSE-2.0

Unless required by applicable law or agreed to in writing, software
distributed under the License is distributed on an "AS IS" BASIS,
WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
See the License for the specific language governing permissions and
limitations under the License.


                                 Apache License
                           Version 2.0, January 2004
                        http://www.apache.org/licenses/

   TERMS AND CONDITIONS FOR USE, REPRODUCTION, AND DISTRIBUTION

   1. Definitions.

      "License" shall mean the terms and conditions for use, reproduction,
      and distribution as defined by Sections 1 through 9 of this document.

      "Licensor" shall mean the copyright owner or entity authorized by
      the copyright owner that is granting the License.

      "Legal Entity" shall mean the union of the acting entity and all
      other entities that control, are controlled by, or are under common
      control with that entity. For the purposes of this definition,
      "control" means (i) the power, direct or indirect, to cause the
      direction or management of such entity, whether by contract or
      otherwise, or (ii) ownership of fifty percent (50%) or more of the
      outstanding shares, or (iii) beneficial ownership of such entity.

      "You" (or "Your") shall mean an individual or Legal Entity
      exercising permissions granted by this License.

      "Source" form shall mean the preferred form for making modifications,
      including but not limited to software source code, documentation
      source, and configuration files.

      "Object" form shall mean any form resulting from mechanical
      transformation or translation of a Source form, including but
      not limited to compiled object code, generated documentation,
      and conversions to other media types.

      "Work" shall mean the work of authorship, whether in Source or
      Object form, made available under the License, as indicated by a
      copyright notice that is included in or attached to the work
      (an example is provided in the Appendix below).

      "Derivative Works" shall mean any work, whether in Source or Object
      form, that is based on (or derived from) the Work and for which the
      editorial revisions, annotations, elaborations, or other modifications
      represent, as a whole, an original work of authorship. For the purposes
      of this License, Derivative Works shall not include works that remain
      separable from, or merely link (or bind by name) to the interfaces of,
      the Work and Derivative Works thereof.

      "Contribution" shall mean any work of authorship, including
      the original version of the Work and any modifications or additions
      to that Work or Derivative Works thereof, that is intentionally
      submitted to Licensor for inclusion in the Work by the copyright owner
      or by an individual or Legal Entity authorized to submit on behalf of
      the copyright owner. For the purposes of this definition, "submitted"
      means any form of electronic, verbal, or written communication sent
      to the Licensor or its representatives, including but not limited to
      communication on electronic mailing lists, source code control systems,
      and issue tracking systems that are managed by, or on behalf of, the
      Licensor for the purpose of discussing and improving the Work, but
      excluding communication that is conspicuously marked or otherwise
      designated in writing by the copyright owner as "Not a Contribution."

      "Contributor" shall mean Licensor and any individual or Legal Entity
      on behalf of whom a Contribution has been received by Licensor and
      subsequently incorporated within the Work.

   2. Grant of Copyright License. Subject to the terms and conditions of
      this License, each Contributor hereby grants to You a perpetual,
      worldwide, non-exclusive, no-charge, royalty-free, irrevocable
      copyright license to reproduce, prepare Derivative Works of,
      publicly display, publicly perform, sublicense, and distribute the
      Work and such Derivative Works in Source or Object form.

   3. Grant of Patent License. Subject to the terms and conditions of
      this License, each Contributor hereby grants to You a perpetual,
      worldwide, non-exclusive, no-charge, royalty-free, irrevocable
      (except as stated in this section) patent license to make, have made,
      use, offer to sell, sell, import, and otherwise transfer the Work,
      where such license applies only to those patent claims licensable
      by such Contributor that are necessarily infringed by their
      Contribution(s) alone or by combination of their Contribution(s)
      with the Work to which such Contribution(s) was submitted. If You
      institute patent litigation against any entity (including a
      cross-claim or counterclaim in a lawsuit) alleging that the Work
      or a Contribution incorporated within the Work constitutes direct
      or contributory patent infringement, then any patent licenses
      granted to You under this License for that Work shall terminate
      as of the date such litigation is filed.

   4. Redistribution. You may reproduce and distribute copies of the
      Work or Derivative Works thereof in any medium, with or without
      modifications, and in Source or Object form, provided that You
      meet the following conditions:

      (a) You must give any other recipients of the Work or
          Derivative Works a copy of this License; and

      (b) You must cause any modified files to carry prominent notices
          stating that You changed the files; and

      (c) You must retain, in the Source form of any Derivative Works
          that You distribute, all copyright, patent, trademark, and
          attribution notices from the Source form of the Work,
          excluding those notices that do not pertain to any part of
          the Derivative Works; and

      (d) If the Work includes a "NOTICE" text file as part of its
          distribution, then any Derivative Works that You distribute must
          include a readable copy of the attribution notices contained
          within such NOTICE file, excluding those notices that do not
          pertain to any part of the Derivative Works, in at least one
          of the following places: within a NOTICE text file distributed
          as part of the Derivative Works; within the Source form or
          documentation, if provided along with the Derivative Works; or,
          within a display generated by the Derivative Works, if and
          wherever such third-party notices normally appear. The contents
          of the NOTICE file are for informational purposes only and
          do not modify the License. You may add Your own attribution
          notices within Derivative Works that You distribute, alongside
          or as an addendum to the NOTICE text from the Work, provided
          that such additional attribution notices cannot be construed
          as modifying the License.

      You may add Your own copyright statement to Your modifications and
      may provide additional or different license terms and conditions
      for use, reproduction, or distribution of Your modifications, or
      for any such Derivative Works as a whole, provided Your use,
      reproduction, and distribution of the Work otherwise complies with
      the conditions stated in this License.

   5. Submission of Contributions. Unless You explicitly state otherwise,
      any Contribution intentionally submitted for inclusion in the Work
      by You to the Licensor shall be under the terms and conditions of
      this License, without any additional terms or conditions.
      Notwithstanding the above, nothing herein shall supersede or modify
      the terms of any separate license agreement you may have executed
      with Licensor regarding such Contributions.

   6. Trademarks. This License does not grant permission to use the trade
      names, trademarks, service marks, or product names of the Licensor,
      except as required for reasonable and customary use in describing the
      origin of the Work and reproducing the content of the NOTICE file.

   7. Disclaimer of Warranty. Unless required by applicable law or
      agreed to in writing, Licensor provides the Work (and each
      Contributor provides its Contributions) on an "AS IS" BASIS,
      WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or
      implied, including, without limitation, any warranties or conditions
      of TITLE, NON-INFRINGEMENT, MERCHANTABILITY, or FITNESS FOR A
      PARTICULAR PURPOSE. You are solely responsible for determining the
      appropriateness of using or redistributing the Work and assume any
      risks associated with Your exercise of permissions under this License.

   8. Limitation of Liability. In no event and under no legal theory,
      whether in tort (including negligence), contract, or otherwise,
      unless required by applicable law (such as deliberate and grossly
      negligent acts) or agreed to in writing, shall any Contributor be
      liable to You for damages, including any direct, indirect, special,
      incidental, or consequential damages of any character arising as a
      result of this License or out of the use or inability to use the
      Work (including but not limited to damages for loss of goodwill,
      work stoppage, computer failure or malfunction, or any and all
      other commercial damages or losses), even if such Contributor
      has been advised of the possibility of such damages.

   9. Accepting Warranty or Additional Liability. While redistributing
      the Work or Derivative Works thereof, You may choose to offer,
      and charge a fee for, acceptance of support, warranty, indemnity,
      or other liability obligations and/or rights consistent with this
      License. However, in accepting such obligations, You may act only
      on Your own behalf and on Your sole responsibility, not on behalf
      of any other Contributor, and only if You agree to indemnify,
      defend, and hold each Contributor harmless for any liability
      incurred by, or claims asserted against, such Contributor by reason
      of your accepting any such warranty or additional liability.

   END OF TERMS AND CONDITIONS
