# VS-01 铝件表面视觉质检工位（多窗体离线仿真）

> **已并入综合工作台**：本案例已并入 [`EplMediaGameSuiteWorkbench`](../EplMediaGameSuiteWorkbench/README.md) 的多窗口综合实训；本目录保留为**单知识点速查版**，可继续单独打开，窗口尺寸等本地修改不会被覆盖。

本案例是多窗体离线视觉教学原型，拆分为“工位总览、单件检测、OK/NG 数据标注、仿真相机采集”四个可独立排列的窗口，避免将全部操作堆在一个超大窗体中。每个窗口均有固定在底部的状态栏，且可从其他工作区互相打开。标注工作区支持 ROI 平均 RGB/HEX 读取，并分别保存分类 ROI 图片和 YOLO 检测图/标签；随附 Python 脚本可准备数据集并调用 Ultralytics 训练。可在“文件 → 教学案例 → OpenCV 工业表面质检工位（多窗体离线仿真）”打开。

参考了 CVAT 的人工标注/数据集导出边界，以及 Ultralytics 的分类和 YOLO 检测数据格式；本案例实现的是小型单 ROI 离线采集流程，不是 CVAT 替代品或完整标注平台。它不连接工业相机、PLC、传送带或剔除器，也未在真实产线上验证，不能直接作为量产放行工具。

## 不联网运行与依赖

项目通过 `OpenCvSharp4` 和 `OpenCvSharp4.runtime.win` 提供托管接口及 Windows 原生 OpenCV 运行时。运行时 DLL 随 `EplStudio.Runtime` 依赖清单复制到生成程序输出目录，无需目标电脑联网下载 NuGet 包。开发机器构建/还原工程时仍须预先缓存这些 NuGet 包，或在可访问的包源上完成一次还原；已构建程序运行不依赖网络。

运行平台是 Windows x64/x86。Linux、macOS 摄像头采集、CUDA 和额外 OpenCV contrib 模块不属于当前发行配置。OpenCV 相关 NuGet 包采用其各自声明的许可证；重新分发应用时请保留对应许可证/第三方声明。

## 多窗体工作流程

1. 启动后进入“工位总览”，通过按钮打开“单件检测”“OK/NG 数据标注”或“仿真相机采集”。窗口是独立 WPF 窗口，可移动、并排放置或放到不同显示器；再次点击导航按钮会重新显示已有工作区。样例画布采用固定尺寸，窗口不可缩放，避免控件被裁切并保证状态栏始终位于画布底部。
2. 在“仿真相机采集”设置仿真帧宽高，启动虚拟源，选择文件路径采集一帧并发送到“单件检测”。也可直接在“单件检测”生成演示图或载入 PNG/JPEG/BMP/TIFF 本地图片。
3. 在“单件检测”调整灰度阈值与最小缺陷面积并执行规则检测。检查 PASS/FAIL、缺陷数/面积、节拍及本实例累计计数；仿真工件预期 FAIL。
4. 从检测窗口打开“OK/NG 数据标注”，点击“从单件检测窗口载入当前图”复用当前图像，再设置 ROI 并保存人工标签。也可以单独加载本地图像。ROI 输入以原图像素为单位。
5. 所有工作区的状态提示固定在窗体底部；错误会显示在对应状态栏并写入程序控制台。由于 EPL 样例使用固定坐标画布，工作区设置为不可缩放，状态栏保持贴近底边。面积单位为像素²，不是标定后的物理尺寸。

### 在 IDE 左侧切换界面代码

- 展开左侧“项目”工具窗格中的 `forms` 文件夹，可看到每个窗体各自的 `*.json` 布局文件和同名 `*.e` 事件代码文件。
- 在 `InspectionForm.e`、`DatasetForm.e` 或 `CameraForm.e` 上右键，选择“打开窗体代码”，可在中央代码编辑区切换到该工作区的事件处理代码；双击对应 `.json` 会打开窗体设计器，可查看/编辑窗体尺寸、控件位置、字体和提示等属性。编辑后按 `Ctrl+S` 保存，再生成运行验证。
- `MainForm.e` 是总览页导航代码。顶部编辑器文档标签可在已打开的代码文件间切换；若项目树不可见，可从 IDE“视图 → 工具窗口 → 项目”重新打开并点击“定位”。
- 这是在 IDE 既有项目树和多窗体运行能力上的案例组织方式，本次没有修改 EplStudio 软件本体。

## 仿真相机与真实相机接入

- 在“仿真相机采集”窗体设置尺寸并启动仿真相机，再点击“采集一帧并发送到检测窗口”，可在不连接硬件的情况下生成带帧号的图像、保存到用户选择的位置并载入检测工作区。停止相机不会清除已保存帧。
- 运行时通过 `ICameraFrameSource` 抽象图像帧，并用 `CameraFrameSourceRegistry.Register(name, factory)` 注册真实相机适配器；`StartProvider(name, index)` 显式选择后端。相机设备无法打开/读取时会失败显示，不会自动切换虚拟图像冒充真实采集。
- 当前实现的物理设备后端只有 OpenCV `VideoCapture` + Windows DirectShow（适用于部分 UVC/驱动已暴露给 DirectShow 的摄像头）。海康机器人/海康威视、大华、华睿、度申等 GigE/USB3 Vision 工业相机的原生 SDK/GenICam 适配器尚未包含，也未在该工作区测试；需根据具体型号、SDK/驱动版本、位数及授权单独编写/验证 `ICameraFrameSource` 插件。不能仅凭品牌名称宣称兼容。
- 已有接口是后端接入点，不代表已通过触发、掉线恢复、多相机并发、曝光/增益、硬件时间戳、长时间压力或产线安全验证。真实工控机和相机接入需单独做设备验收。

## OK/NG 标注与 ROI 颜色

1. 载入一张原图。设置 `X/Y/宽/高`（原图像素，不是预览控件坐标），点击“预览 ROI / 读取颜色”；绿色框标出该 ROI，同时显示平均 RGB 和 HEX 颜色。坐标越界、未载图和非法值会明确报错。
2. 确认 ROI 后点击“标记并保存 OK”或“标记并保存 NG”。按钮会保存 ROI 裁剪图用于分类，并保存未叠加的完整原图用于检测。
3. 默认数据目录在系统“文档”目录下的 `EplStudio\VisionDataset`（由 Windows 文档目录设置决定）。`classification\OK`、`classification\NG` 保存裁剪分类图；`detection\images` 保存原图；`detection\labels` 保存配对 YOLO 标签。NG 标签为 class 0 的归一化矩形框，OK 标签为空文件（表示负样本）。唯一文件名不会覆盖已有图片。
4. 当前每张图只标注一个矩形 ROI/缺陷框；ROI 裁剪和平均颜色读取是人工辅助标注，不是模型推理或在线自动学习。多缺陷实例、任意形状 mask、批次分组、数据集版本控制及模型在 IDE 窗口内推理尚未实现。其中 ROI 几何（缩放比例计算、像素坐标归一化、路径遍历防护）的离线教学版已由 [`EplMediaGameSuiteWorkbench`](../EplMediaGameSuiteWorkbench/README.md) 的 `ImageLab` 子窗口补齐；多缺陷推理、任意形状 mask 与数据集版本控制仍属于 `docs/OpenCvAiVisionRoadmap.md` 的后续规划，本工作台不宣称已实现。

## YOLO 训练入门

使用 Python 3.10+，在案例目录下进入 `vision-ai` 子目录（或将该目录复制到训练机）：

```powershell
$venv = Join-Path $env:LOCALAPPDATA 'EplStudio\VisionYoloEnv'
python -m venv $venv
& (Join-Path $venv 'Scripts\Activate.ps1')
python -m pip install -r requirements.txt
$dataset = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'EplStudio\VisionDataset'
$modelRuns = Join-Path $dataset 'VisionRuns'
python vision_dataset.py prepare-classification --dataset $dataset --output (Join-Path $dataset 'YOLOPreparedClassification')
python vision_dataset.py train-classification --data (Join-Path $dataset 'YOLOPreparedClassification') --model yolo11n-cls.pt --epochs 100 --project $modelRuns
python vision_dataset.py prepare-detection --dataset $dataset --output (Join-Path $dataset 'YOLOPreparedDetection')
python vision_dataset.py train-detection --data (Join-Path $dataset 'YOLOPreparedDetection\data.yaml') --model yolo11n.pt --epochs 100 --project $modelRuns
```

分类/检测准备都会按 OK、NG 分层划分训练/验证集，且每类至少需要 2 张图；训练集输出目录必须为空或不存在，已有文件不会覆盖。训练 Ultralytics 需要匹配的 PyTorch 环境和预训练权重；首次安装/下载权重可能需要网络，并受 Ultralytics、PyTorch、预训练权重许可证约束。上面的命令将模型保存在文档目录下的 `EplStudio\VisionDataset\VisionRuns`；同名训练目录存在时拒绝覆盖。虚拟环境和模型文件均放在样例源码目录之外，避免把大型 AI 依赖/权重混入 IDE 安装包。随机按图片划分只适合练习；生产验证须按工件批次/采集会话隔离，避免近似图像泄漏。

## EPL 组件 API

在设计器工具箱“媒体”分类添加 `OpenCV` 非可视组件，示例中名称为 `OpenCV1`：

```epl
OpenCV1.CreateDemoImage();
OpenCV1.Load("D:\\样本\\part.png");
OpenCV1.Crop(10, 10, 320, 240);
OpenCV1.AddTextWatermark("离线样本", 20, 40);
OpenCV1.ConfigureInspection("80", "25");
逻辑 合格 = OpenCV1.InspectSurface();
文本 预览路径 = OpenCV1.SavePreview();
设置控件文本("图像预览", 预览路径);
文本 保存路径 = OpenCV1.Save("VS01_Inspection.png");
OpenCV1.Reset();
```

- `CreateDemoImage()` 生成含已知暗缺陷的确定性铝件仿真图；`Load(path)` 载入图片。`Reset()` 回到当前工件原图。
- `ConfigureInspection(thresholdText, minimumAreaText)` 配置 0–255 灰度阈值和 1–1000000 px² 最小轮廓面积；非法文本或越界值会显式报错。
- `InspectSurface()` 以二值反相阈值分割暗色连通域，按最小轮廓面积筛选并绘制红色轮廓/矩形框。当前判定规则是“至少一处合格暗区域即 FAIL”，适合离线演示及规则原型，不可直接当作量产验收规范。
- 只读指标包括 `DefectCount`、`TotalDefectArea`、`LargestDefectArea`、`InspectionPassed`、`InspectionCycleTimeMs`、`TotalInspections`、`PassedInspections`、`FailedInspections`；`ResetInspectionCounters()` 只清本实例内存计数。
- 仍可调用 `ToGray()`、`Blur(kernelSize)`、`Canny(low, high)`、`Threshold(value)`、`Resize(width, height)` 和 `DrawContours()` 执行独立图像处理步骤。`Save(path)` 保存结果；相对路径基于用户“图片”目录。`SavePreview()` 返回临时 PNG 路径，可通过 `设置控件文本("图像预览", 路径)` 更新界面。
- `SetRoi(x,y,width,height)` 设置相对原图的像素 ROI；`SaveRoiPreview()` 用绿色框预览；`MeasureRoiColor()` 返回该区域平均 RGB/HEX；`SaveTrainingSample(datasetDirectory, "OK"|"NG")` 持久化裁剪图、原图和分类/检测标签。
- ROI 属性包括 `HasSelectedRoi`、`RoiX`、`RoiY`、`RoiWidth`、`RoiHeight`。普通图像载入会清除旧 ROI，ROI 越界不会被钳制或静默接受。
- 只读属性还包括 `SourcePath`、`OutputPath`、`LastOperation`、`Width`、`Height`、`Channels`、`ContourCount`、`IsLoaded`。未载入图像时执行处理/保存会明确抛出异常。
- 组件持有的 Mat 和临时预览图会在窗体关闭时释放。当前组件不含工业相机 SDK/GenICam 采集、硬触发、PLC 通信、安全联锁、编码器同步、相机标定、物理尺寸测量、DNN 推理、CUDA 或 OpenCV contrib。真实部署需依路线图完成设备集成、模型验证、误检/漏检验收、节拍测试、安全联锁与现场责任人确认；此样例不宣称具备量产认证。

## 参考与后续规划

- [CVAT](https://github.com/cvat-ai/cvat)：人工图像/视频标注、质量检查和数据集格式导出。
- [Ultralytics YOLO](https://github.com/ultralytics/ultralytics)：分类/检测训练、验证和模型导出工作流。
- [Anomalib](https://github.com/openvinotoolkit/anomalib)：工业视觉异常检测研究，可用于后续比较正常样本为主的异常检测路线。
- [MVTec HALCON](https://www.mvtec.com/products/halcon)：工业视觉产品与完整检测流程参考。
- [Xceed WPF Toolkit / AvalonDock](https://github.com/xceedsoftware/wpftoolkit/tree/master/ExtendedWPFToolkitSolution/Src/Xceed.Wpf.AvalonDock)：开源 WPF 文档/工具窗格停靠和多文档交互参考。本案例采用现有 EPL 多窗体能力实现独立工作区；按要求没有修改 EplStudio 的 IDE 停靠框架，也没有复制该项目代码。
- 本仓库分阶段计划：`docs/OpenCvAiVisionRoadmap.md`。
