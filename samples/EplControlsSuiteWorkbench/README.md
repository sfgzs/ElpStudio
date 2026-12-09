# EPL 选择与输入控件多窗口实训台

对照《ELP 完善计划书》第 22 阶段的多窗口实训台：七种此前从未在案例中出现过的选择与输入控件，全部离线运行。

## 子窗口

- **下拉框Lab**：选项（竖线分隔）、选择索引、选择项、可编辑下拉框；SelectionChanged 事件联动。对应 C# ComboBox.SelectedItem / SelectedIndex / TextChanged。
- **勾选单选Lab**：勾选状态 选中 的读取与设置；ClickHandler 在勾选与取消时都触发；单选按钮同窗互斥。对应 C# IsChecked / Checked / Unchecked / GroupName。
- **列表Lab**：ListBox 选项与选择索引、SelectionMode 多选；SelectionChanged 事件。对应 C# ListBox.SelectedIndex / SelectedItems / SelectionMode。
- **滑条进度Lab**：范围控件 值 的读取与设置；ValueChanged 事件实时联动；进度条 IsIndeterminate 不确定模式。对应 C# RangeBase.Value / ValueChanged。
- **日期Lab**：日期控件选中日期的读取与设置；SelectedDateChanged 事件；配合日期时间能力做间隔计算。对应 C# DatePicker.SelectedDate。
- **综合表单Lab**：把输入框、下拉框、勾选框、单选按钮、滑条、日期控件组合成一个设备登记表单：逐项收集 → 预览 → 提交回传总览窗。

## 关键知识点

- ComboBox：选项竖线分隔、`组件.选择索引`（-1 空选）、`组件.选择项`、`IsEditable` + TextChanged、`设置控件属性(...ItemsSource)` 动态填充。
- CheckBox：`组件.选中` 读写布尔；ClickHandler 勾选与取消都触发，事件内读 `选中` 区分。
- RadioButton：同窗体自动互斥（统一 GroupName）；ClickHandler 感知切换。
- ListBox：与 ComboBox 相同的索引读取方式；`SelectionMode=Extended` 多选；完整 SelectedItems 遍历归 C# 专属。
- Slider / ProgressBar：`组件.值` 读写（范围约束自动生效）；`CustomEventName=ValueChanged` 做实时联动；`IsIndeterminate` 不确定模式。
- DatePicker：设计器 Text 写初始日期；`组件.文本` 读取；SelectedDateChanged 自动映射；配合 `日期时间.解析` 与 `时间间隔.总天数` 计算区间。
- 综合表单：必填校验 → 收集七种控件的值 → 回传父窗子程序 `总记录(...)`。

## 边界（归入 C# 专属生态，EPL 不实现）

- SelectedItems 逐项遍历、ListBox 运行期增删项、ThreeState、DropDownOpened/Closed、BlackoutDates、Thumb/TickBar 细节。

## 自动验证

见 `src/EplStudio.Tests/EplControlsCapabilityTests.cs` 与 `verification-temp/verify_epl_controls.py`（真实 CompilerHost 构建 + 生成代码 marker）。
