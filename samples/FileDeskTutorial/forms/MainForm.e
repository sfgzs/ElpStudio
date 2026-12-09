子程序 初始化() {
	尝试 {
		工作区文件.CreateDirectory("Inbox");
		工作区文件.CreateDirectory("Archive");
		工作区文件.CreateDirectory("Logs");
		如果 (!工作区文件.FileExists("settings.ini")) {
			工作区文件.WriteIniValue("settings.ini", "Workspace", "Name", "FileDeskData");
		}
		文本 工作区名称 = 工作区文件.ReadIniValue("settings.ini", "Workspace", "Name", "默认工作区");
		如果 (!工作区文件.FileExists("settings.json")) {
			工作区文件.WriteJsonValue("settings.json", "theme", "浅色");
			工作区文件.WriteJsonValue("settings.json", "language", "zh-CN");
		}
		文本 界面主题 = 工作区文件.ReadJsonValue("settings.json", "theme", "默认");
		if (!工作区文件.FileExists("settings.xml")) {
			工作区文件.WriteXmlElementValue("settings.xml", "Theme", 界面主题);
			工作区文件.WriteXmlElementValue("settings.xml", "Workspace", 工作区名称);
		}
		文本 XML工作区 = 工作区文件.ReadXmlElementValue("settings.xml", "Workspace", "默认工作区");
		如果 (!工作区文件.FileExists("Inbox/demo.csv")) {
			工作区文件.WriteCsv("Inbox/demo.csv", [["编号", "设备名称", "状态"], ["1001", "温度传感器", "正常"], ["1002", "水泵控制器", "待检查"]]);
		}
		设置控件文本("操作状态", "工作区已就绪：" + XML工作区 + "，界面主题：" + 界面主题 + "。文件仅存放在程序目录的 FileDeskData 沙箱中。");
		扫描收件箱();
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "初始化失败：" + 错误.Message);
	}
}

子程序 扫描收件箱() {
	尝试 {
		刷新磁盘空间();
		文本[] 文件列表 = 工作区文件.ListFiles("Inbox", "*.csv");
		整数 匹配数 = 0;
		文本 清单 = "";
		遍历 (文本 文件名 in 文件列表) {
			清单 += 文件名 + "\n";
			匹配数++;
		}
		如果 (匹配数 == 0) {
			清单 = "收件箱中没有 CSV 文件。";
		}
		设置控件文本("文件清单", 清单);
		设置控件文本("文件数量", "CSV 文件数：" + 匹配数);
		设置控件文本("操作状态", "扫描完成。当前操作范围：FileDeskData/Inbox");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "扫描失败：" + 错误.Message);
	}
}

子程序 检测重复文件() {
	尝试 {
		变量 重复报告 = 工作区文件.FindDuplicateFiles("Inbox", "*", 真, 1000);
		工作区文件.WriteCsv("Logs/duplicate-report.csv", 重复报告);
		整数 重复候选数量 = 0;
		遍历 (文本[] 文件 in 重复报告) {
			如果 (文件[3] == "重复候选") {
				重复候选数量++;
			}
		}
		设置控件文本("文件预览", "重复候选文件数：" + 重复候选数量 + "\n详细报告：Logs/duplicate-report.csv");
		设置控件文本("操作状态", "重复检测完成：发现 " + 重复候选数量 + " 个重复候选。未删除或移动任何文件；请核对 SHA-256 和报告后再决定如何处理。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "重复文件检测失败：" + 错误.Message);
	}
}

子程序 创建可恢复备份() {
	尝试 {
		工作区文件.CreateVerifiedBackup("Inbox", "Archive/Inbox.verified.zip");
		设置控件文本("操作状态", "带 SHA-256 清单的安全备份已创建：Archive/Inbox.verified.zip。不会覆盖已有备份；请另行复制到其他磁盘保存。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "安全备份失败（已有备份不会被覆盖）: " + 错误.Message);
	}
}

子程序 校验并恢复可恢复备份() {
	逻辑 恢复已完成 = 假;
	尝试 {
		变量 校验报告 = 工作区文件.VerifyFileBackup("Archive/Inbox.verified.zip");
		工作区文件.WriteCsv("Logs/backup-verification.csv", 校验报告);
		变量 恢复清单 = 工作区文件.RestoreFileBackup("Archive/Inbox.verified.zip", "BackupRestored");
		恢复已完成 = 真;
		工作区文件.WriteCsv("Logs/backup-restore-manifest.csv", 恢复清单);
		设置控件文本("文件预览", "校验报告：Logs/backup-verification.csv\n恢复清单：Logs/backup-restore-manifest.csv\n恢复目录：BackupRestored");
		设置控件文本("操作状态", "备份内容已校验并恢复为独立目录 BackupRestored；Inbox 未被覆盖。");
	} 捕获(异常 错误) {
		如果 (恢复已完成) {
			设置控件文本("操作状态", "备份已校验并恢复到 BackupRestored，但恢复清单保存失败：" + 错误.Message);
		} 否则 {
			设置控件文本("操作状态", "安全备份校验或恢复失败；Inbox 未被覆盖，且已有恢复目标不会被覆盖：" + 错误.Message);
		}
	}
}

子程序 搜索CSV内容() {
	尝试 {
		变量 搜索结果 = 工作区文件.SearchTextFiles("Inbox", "*.csv", "温度", 假, "UTF-8", 100);
		工作区文件.WriteCsv("Logs/search-results.csv", 搜索结果);
		整数 匹配数量 = 0;
		文本 结果文本 = "文件 | 行号 | 内容\n";
		遍历 (文本[] 匹配 in 搜索结果) {
			如果 (匹配[3] == "匹配") {
				匹配数量++;
				结果文本 += 匹配[0] + " | " + 匹配[1] + " | " + 匹配[2] + "\n";
			}
		}
		如果 (匹配数量 == 0) {
			结果文本 = "没有找到包含“温度”的 CSV 行。";
		}
		设置控件文本("文件预览", 结果文本);
		设置控件文本("操作状态", "CSV 内容搜索完成：找到 " + 匹配数量 + " 行；结果已写入 Logs/search-results.csv。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "CSV 搜索失败：" + 错误.Message);
	}
}

子程序 预览扩展名分类() {
	尝试 {
		文本[] 文件列表 = 工作区文件.ListFiles("Inbox", "*");
		变量 操作清单 = 工作区文件.PreviewFilesByExtension(文件列表, "Archive/ByExtension");
		工作区文件.WriteCsv("Logs/classification-preview.csv", 操作清单);
		整数 可复制数量 = 0;
		整数 冲突数量 = 0;
		遍历 (文本[] 操作 in 操作清单) {
			如果 (操作[3] == "可复制") {
				可复制数量++;
			} 否则 {
				冲突数量++;
			}
		}
		设置控件文本("操作状态", "分类预览完成：可复制 " + 可复制数量 + " 个，冲突 " + 冲突数量 + " 个。未修改文件；详情：Logs/classification-preview.csv。确认后点击“确认并复制分类”。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "分类预览失败：" + 错误.Message);
	}
}

子程序 执行扩展名分类() {
	逻辑 分类复制已完成 = 假;
	尝试 {
		文本[] 文件列表 = 工作区文件.ListFiles("Inbox", "*");
		变量 操作清单 = 工作区文件.CopyFilesByExtension(文件列表, "Archive/ByExtension");
		分类复制已完成 = 真;
		工作区文件.WriteCsv("Logs/classification-manifest.csv", 操作清单);
		整数 已复制数量 = 0;
		整数 已跳过数量 = 0;
		遍历 (文本[] 操作 in 操作清单) {
			如果 (操作[3] == "已复制") {
				已复制数量++;
			} 否则 如果 (操作[3] == "跳过：目标已存在" || 操作[3] == "跳过：批次内目标重名") {
				已跳过数量++;
			}
		}
		工作区文件.AppendText("Logs/activity.log", "扩展名分类复制完成：复制 " + 已复制数量 + " 个，跳过 " + 已跳过数量 + " 个。\n");
		设置控件文本("操作状态", "分类复制完成：复制 " + 已复制数量 + " 个，跳过 " + 已跳过数量 + " 个；源文件保留。详情：Logs/classification-manifest.csv。");
	} 捕获(异常 错误) {
		如果 (分类复制已完成) {
			设置控件文本("操作状态", "分类复制已完成，但操作清单或日志写入失败：" + 错误.Message + "。请检查 Archive/ByExtension 和 Logs。");
		} 否则 {
			设置控件文本("操作状态", "分类复制失败：" + 错误.Message + "。程序会尝试回滚本批新文件；请检查分类目录。");
		}
	}
}

子程序 刷新磁盘空间() {
	尝试 {
		小数 总容量GiB = 工作区文件.GetTotalDiskSpace() / 1073741824.0;
		小数 可用容量GiB = 工作区文件.GetAvailableFreeSpace() / 1073741824.0;
		设置控件文本("磁盘空间", "沙箱所在卷剩余：" + Convert.ToString(可用容量GiB) + " GiB / " + Convert.ToString(总容量GiB) + " GiB（查询时）");
	} 捕获(异常 错误) {
		设置控件文本("磁盘空间", "磁盘空间查询失败：" + 错误.Message);
	}
}

子程序 批量归档复制() {
	逻辑 批量复制已完成 = 假;
	尝试 {
		工作区文件.CreateDirectory("Archive");
		文本[] 文件列表 = 工作区文件.ListFiles("Inbox", "*.csv");
		变量 操作清单 = 工作区文件.CopyFilesBatch(文件列表, "Archive");
		批量复制已完成 = 真;
		工作区文件.WriteCsv("Logs/archive-manifest.csv", 操作清单);
		整数 已复制数量 = 0;
		整数 已跳过数量 = 0;
		遍历 (文本[] 操作 in 操作清单) {
			如果 (操作[2] == "已复制") {
				已复制数量++;
			} 否则 如果 (操作[2] == "跳过：目标已存在" || 操作[2] == "跳过：批次内目标重名") {
				已跳过数量++;
			}
		}
		工作区文件.AppendText("Logs/activity.log", "批量复制完成：复制 " + 已复制数量 + " 个，跳过冲突 " + 已跳过数量 + " 个；操作清单已保存。\n");
		设置控件文本("操作状态", "归档完成：复制 " + 已复制数量 + " 个，跳过冲突 " + 已跳过数量 + " 个；清单：Logs/archive-manifest.csv。源文件未删除。");
		刷新归档预览();
	} 捕获(异常 错误) {
		如果 (批量复制已完成) {
			设置控件文本("操作状态", "文件复制已完成，但写入操作清单、日志或刷新界面失败：" + 错误.Message + "。请检查 Archive 和 Logs。");
		} 否则 {
			设置控件文本("操作状态", "归档失败：" + 错误.Message + "。复制过程会尝试清理本批新文件；请检查 Archive 后再重试。");
		}
	}
}

子程序 批量归档移动() {
	逻辑 批量移动已完成 = 假;
	尝试 {
		工作区文件.CreateDirectory("Archive");
		文本[] 文件列表 = 工作区文件.ListFiles("Inbox", "*.csv");
		变量 操作清单 = 工作区文件.MoveFilesBatch(文件列表, "Archive");
		批量移动已完成 = 真;
		工作区文件.WriteCsv("Logs/move-manifest.csv", 操作清单);
		整数 已移动数量 = 0;
		整数 已跳过数量 = 0;
		遍历 (文本[] 操作 in 操作清单) {
			如果 (操作[2] == "已移动") {
				已移动数量++;
			} 否则 如果 (操作[2] == "跳过：目标已存在" || 操作[2] == "跳过：批次内目标重名") {
				已跳过数量++;
			}
		}
		工作区文件.AppendText("Logs/activity.log", "批量移动完成：移动 " + 已移动数量 + " 个，跳过冲突 " + 已跳过数量 + " 个；清单已保存。\n");
		扫描收件箱();
		设置控件文本("操作状态", "移动完成：移动 " + 已移动数量 + " 个，跳过冲突 " + 已跳过数量 + " 个；清单：Logs/move-manifest.csv。成功移动的源路径已清空。");
	} 捕获(异常 错误) {
		如果 (批量移动已完成) {
			设置控件文本("操作状态", "文件移动已完成，但写入操作清单、日志或刷新界面失败：" + 错误.Message + "。请检查 Archive、Inbox 和 Logs。");
		} 否则 {
			设置控件文本("操作状态", "移动失败：" + 错误.Message + "。程序会尝试恢复源文件；如报告暂存目录，请先备份该目录再处理。");
		}
	}
}

子程序 压缩收件箱() {
	尝试 {
		如果 (工作区文件.FileExists("Archive/Inbox.zip")) {
			设置控件文本("操作状态", "Archive/Inbox.zip 已存在；为防止覆盖旧归档，本次未压缩。");
			返回;
		}
		工作区文件.CreateZipFromDirectory("Inbox", "Archive/Inbox.zip");
		工作区文件.AppendText("Logs/activity.log", "收件箱已压缩到 Archive/Inbox.zip。\n");
		设置控件文本("操作状态", "压缩完成：Archive/Inbox.zip。原始文件仍保留在 Inbox。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "压缩失败：" + 错误.Message);
	}
}

子程序 解压归档() {
	尝试 {
		如果 (!工作区文件.FileExists("Archive/Inbox.zip")) {
			设置控件文本("操作状态", "尚未创建 Archive/Inbox.zip；请先压缩收件箱。");
			返回;
		}
		如果 (工作区文件.DirectoryExists("Restored")) {
			设置控件文本("操作状态", "Restored 目录已存在；为避免覆盖，未解压。");
			返回;
		}
		工作区文件.ExtractZip("Archive/Inbox.zip", "Restored");
		设置控件文本("操作状态", "解压完成：文件已安全写入 FileDeskData/Restored。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "解压失败：" + 错误.Message);
	}
}

子程序 预览示例CSV() {
	尝试 {
		变量 csv记录 = 工作区文件.ReadCsv("Inbox/demo.csv");
		文本 csv内容 = "";
		整数 行数 = 0;
		遍历 (文本[] 行 in csv记录) {
			csv内容 += 行[0] + " | " + 行[1] + " | " + 行[2] + "\n";
			行数++;
		}
		设置控件文本("文件预览", csv内容);
		设置控件文本("操作状态", "已解析 CSV 记录：" + 行数 + " 行；写入和读取都由沙箱文件管理器完成。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "读取失败：" + 错误.Message);
	}
}

子程序 刷新归档预览() {
	尝试 {
		文本[] 文件列表 = 工作区文件.ListFiles("Archive", "*.csv");
		整数 归档数 = 0;
		文本 清单 = "";
		遍历 (文本 文件名 in 文件列表) {
			清单 += 文件名 + "\n";
			归档数++;
		}
		如果 (归档数 == 0) {
			清单 = "归档目录为空。";
		}
		设置控件文本("文件预览", "Archive/\n" + 清单);
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "读取归档清单失败：" + 错误.Message);
	}
}
