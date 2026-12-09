引用 main;

子程序 初始化() {
	尝试 {
		设置向导模式("管理页面", 真);
		工作区.CreateDirectory();
		数据库路径 = 工作区.BaseDirectory + "\\admin-portal.db";
		如果 (!工作区.FileExists("admin-portal.db")) {
			SQLite创建数据库(数据库路径);
		}

		文本[] 迁移 = [
			"CREATE TABLE IF NOT EXISTS Departments (Id INTEGER PRIMARY KEY AUTOINCREMENT, DepartmentCode TEXT NOT NULL UNIQUE, DepartmentName TEXT NOT NULL, ParentCode TEXT, IsActive INTEGER NOT NULL DEFAULT 1 CHECK(IsActive IN (0, 1)))",
			"CREATE TABLE IF NOT EXISTS Employees (Id INTEGER PRIMARY KEY AUTOINCREMENT, EmployeeNo TEXT NOT NULL UNIQUE CHECK(length(trim(EmployeeNo)) BETWEEN 1 AND 20), FullName TEXT NOT NULL CHECK(length(trim(FullName)) BETWEEN 1 AND 40), Department TEXT NOT NULL, Position TEXT NOT NULL, Status TEXT NOT NULL CHECK(Status IN ('在职','停用')), CreatedAtUtc TEXT NOT NULL DEFAULT(strftime('%Y-%m-%dT%H:%M:%fZ','now'))) ",
			"CREATE INDEX IF NOT EXISTS IX_Employees_Department_Status ON Employees (Department, Status)",
			"CREATE TABLE IF NOT EXISTS Roles (Id INTEGER PRIMARY KEY AUTOINCREMENT, RoleCode TEXT NOT NULL UNIQUE, RoleName TEXT NOT NULL, Scope TEXT NOT NULL, Description TEXT NOT NULL)",
			"CREATE TABLE IF NOT EXISTS AuditLog (Id INTEGER PRIMARY KEY AUTOINCREMENT, Action TEXT NOT NULL, ObjectKey TEXT NOT NULL, Details TEXT NOT NULL, Actor TEXT NOT NULL, TimestampUtc TEXT NOT NULL DEFAULT(strftime('%Y-%m-%dT%H:%M:%fZ','now'))) ",
			"CREATE INDEX IF NOT EXISTS IX_AuditLog_TimestampUtc ON AuditLog (TimestampUtc DESC)"
		];
		整数 模式版本 = SQLite执行迁移(数据库路径, 迁移);
		初始化演示数据();
		刷新所有页面();
		同步导航状态();
		设置控件文本("操作状态", "离线工作台已就绪 · SQLite 结构版本 " + 模式版本);
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "初始化失败：" + 错误.Message);
	}
}

子程序 初始化演示数据() {
	尝试 {
		文本[] 命令 = [
			"INSERT INTO Departments (DepartmentCode, DepartmentName, ParentCode) SELECT 'PROD', '生产部', NULL WHERE NOT EXISTS (SELECT 1 FROM Departments WHERE DepartmentCode = 'PROD')",
			"INSERT INTO Departments (DepartmentCode, DepartmentName, ParentCode) SELECT 'QUAL', '质量部', NULL WHERE NOT EXISTS (SELECT 1 FROM Departments WHERE DepartmentCode = 'QUAL')",
			"INSERT INTO Departments (DepartmentCode, DepartmentName, ParentCode) SELECT 'EQUIP', '设备部', NULL WHERE NOT EXISTS (SELECT 1 FROM Departments WHERE DepartmentCode = 'EQUIP')",
			"INSERT INTO Employees (EmployeeNo, FullName, Department, Position, Status) SELECT 'E-1001', '李晨', '生产部', '班组长', '在职' WHERE NOT EXISTS (SELECT 1 FROM Employees WHERE EmployeeNo = 'E-1001')",
			"INSERT INTO Employees (EmployeeNo, FullName, Department, Position, Status) SELECT 'E-1002', '王敏', '质量部', '质检员', '在职' WHERE NOT EXISTS (SELECT 1 FROM Employees WHERE EmployeeNo = 'E-1002')",
			"INSERT INTO Employees (EmployeeNo, FullName, Department, Position, Status) SELECT 'E-1003', '张伟', '设备部', '设备工程师', '在职' WHERE NOT EXISTS (SELECT 1 FROM Employees WHERE EmployeeNo = 'E-1003')",
			"INSERT INTO Employees (EmployeeNo, FullName, Department, Position, Status) SELECT 'E-1004', '陈静', '生产部', '操作员', '在职' WHERE NOT EXISTS (SELECT 1 FROM Employees WHERE EmployeeNo = 'E-1004')",
			"INSERT INTO Employees (EmployeeNo, FullName, Department, Position, Status) SELECT 'E-1005', '赵磊', '质量部', '质检员', '停用' WHERE NOT EXISTS (SELECT 1 FROM Employees WHERE EmployeeNo = 'E-1005')",
			"INSERT INTO Roles (RoleCode, RoleName, Scope, Description) SELECT 'OPERATOR', '现场操作员', '本人 / 指定工位', '录入生产报工与查看本人任务' WHERE NOT EXISTS (SELECT 1 FROM Roles WHERE RoleCode = 'OPERATOR')",
			"INSERT INTO Roles (RoleCode, RoleName, Scope, Description) SELECT 'QUALITY', '质量检验员', '所属质量区域', '记录检验结果与不合格处置' WHERE NOT EXISTS (SELECT 1 FROM Roles WHERE RoleCode = 'QUALITY')",
			"INSERT INTO Roles (RoleCode, RoleName, Scope, Description) SELECT 'SUPERVISOR', '车间主管', '授权车间', '查看生产看板并审批异常' WHERE NOT EXISTS (SELECT 1 FROM Roles WHERE RoleCode = 'SUPERVISOR')",
			"INSERT INTO AuditLog (Action, ObjectKey, Details, Actor) SELECT '初始化', '示例数据', '已准备本地管理工作台示例数据', 'system' WHERE NOT EXISTS (SELECT 1 FROM AuditLog)"
		];
		变量 参数集 = [[], [], [], [], [], [], [], [], [], [], [], []];
		SQLite执行事务(数据库路径, 命令, 参数集);
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "演示数据准备失败：" + 错误.Message);
	}
}

子程序 刷新所有页面() {
	尝试 {
		刷新工作概览();
		刷新员工列表();
		刷新组织角色();
		刷新审计列表();
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "刷新页面数据失败：" + 错误.Message);
	}
}

子程序 刷新工作概览() {
	变量 空参数 = [];
	变量 人员总数 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Employees", 空参数);
	变量 在职人数 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Employees WHERE Status = '在职'", 空参数);
	变量 部门总数 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Departments WHERE IsActive = 1", 空参数);
	变量 审计总数 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM AuditLog", 空参数);
	设置控件文本("人员指标", "" + 人员总数);
	设置控件文本("在职指标", "" + 在职人数);
	设置控件文本("部门指标", "" + 部门总数);
	设置控件文本("审计指标", "" + 审计总数);
	SQLite刷新表格分页("最近审计", 数据库路径, "AuditLog", 1, 8, "TimestampUtc", 真, "", "");
}

子程序 刷新员工列表() {
	文本 员工号筛选 = 控件文本("员工筛选输入");
	变量 总数 = SQLite刷新表格分页("员工台账", 数据库路径, "Employees", 1, 100, "EmployeeNo", 假, "EmployeeNo", 员工号筛选);
	设置控件文本("员工统计", "匹配人员：" + 总数 + " · 最多显示 100 条 · 默认排序：员工号升序");
}

子程序 刷新组织角色() {
	SQLite刷新表格分页("部门目录", 数据库路径, "Departments", 1, 100, "DepartmentCode", 假, "", "");
	SQLite刷新表格分页("角色目录", 数据库路径, "Roles", 1, 100, "RoleCode", 假, "", "");
}

子程序 刷新审计列表() {
	变量 总数 = SQLite刷新表格分页("审计台账", 数据库路径, "AuditLog", 1, 200, "TimestampUtc", 真, "", "");
	设置控件文本("操作状态", "审计视图已刷新 · 显示最近 " + 总数 + " 条（最多 200 条）");
}

子程序 新增员工() {
	尝试 {
		文本 员工号 = 控件文本("员工号输入");
		文本 姓名 = 控件文本("姓名输入");
		员工号 = 员工号.Trim();
		姓名 = 姓名.Trim();
		文本 部门 = Convert.ToString(部门选择.SelectedItem);
		文本 职位 = Convert.ToString(职位选择.SelectedItem);
		如果 (员工号 == "" || 姓名 == "") {
			设置控件文本("操作状态", "请填写员工号和姓名后再新增。");
			返回;
		}
		如果 (部门 == "" || 职位 == "") {
			设置控件文本("操作状态", "请从下拉列表选择部门和职位。");
			返回;
		}
		文本[] 命令 = [
			"INSERT INTO Employees (EmployeeNo, FullName, Department, Position, Status) VALUES ($p0, $p1, $p2, $p3, '在职')",
			"INSERT INTO AuditLog (Action, ObjectKey, Details, Actor) VALUES ('人员新增', $p0, $p1 || ' · ' || $p2 || ' · ' || $p3, 'demo-operator')"
		];
		变量 参数集 = [[员工号, 姓名, 部门, 职位], [员工号, 姓名, 部门, 职位]];
		SQLite执行事务(数据库路径, 命令, 参数集);
		刷新所有页面();
		设置控件文本("操作状态", "已新增人员 " + 员工号 + "；员工记录和审计日志已在同一事务提交。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "新增失败（事务未部分提交）: " + 错误.Message);
	}
}

子程序 切换员工状态() {
	尝试 {
		文本 员工号 = 控件文本("员工号输入");
		员工号 = 员工号.Trim();
		如果 (员工号 == "") {
			设置控件文本("操作状态", "请填写需要切换状态的员工号。");
			返回;
		}
		变量 参数 = [员工号];
		变量 存在数量 = SQLite查询单值(数据库路径, "SELECT COUNT(*) FROM Employees WHERE EmployeeNo = $p0", 参数);
		如果 (存在数量 == 0) {
			设置控件文本("操作状态", "未找到员工号 " + 员工号 + "；没有修改数据。");
			返回;
		}
		文本[] 命令 = [
			"UPDATE Employees SET Status = CASE WHEN Status = '在职' THEN '停用' ELSE '在职' END WHERE EmployeeNo = $p0",
			"INSERT INTO AuditLog (Action, ObjectKey, Details, Actor) SELECT '人员状态变更', $p0, '状态已切换', 'demo-operator' WHERE EXISTS (SELECT 1 FROM Employees WHERE EmployeeNo = $p0)"
		];
		变量 参数集 = [[员工号], [员工号]];
		SQLite执行事务(数据库路径, 命令, 参数集);
		刷新所有页面();
		设置控件文本("操作状态", "已切换员工 " + 员工号 + " 的状态，并记录审计事件。");
	} 捕获(异常 错误) {
		设置控件文本("操作状态", "状态切换失败（事务未部分提交）: " + 错误.Message);
	}
}

子程序 筛选员工() {
	刷新员工列表();
	设置控件文本("操作状态", "人员筛选已应用。输入部分或完整员工号；查询值通过参数传递。");
}

子程序 清除员工筛选() {
	设置控件文本("员工筛选输入", "");
	刷新员工列表();
	设置控件文本("操作状态", "人员筛选已清除。");
}

子程序 显示概览() {
	向导跳转到页("管理页面", 0);
	同步导航状态();
	设置控件文本("面包屑", "工作台  /  组织管理  /  工作概览");
	刷新工作概览();
}

子程序 显示人员() {
	向导跳转到页("管理页面", 1);
	同步导航状态();
	设置控件文本("面包屑", "工作台  /  组织管理  /  人员台账");
	刷新员工列表();
}

子程序 显示组织() {
	向导跳转到页("管理页面", 2);
	同步导航状态();
	设置控件文本("面包屑", "工作台  /  组织管理  /  组织与角色");
	刷新组织角色();
}

子程序 显示审计() {
	向导跳转到页("管理页面", 3);
	同步导航状态();
	设置控件文本("面包屑", "工作台  /  系统管理  /  操作审计");
	刷新审计列表();
}

子程序 同步导航状态() {
	整数 当前页面 = 向导当前页("管理页面");
	文本 激活背景 = "#FF287FA8";
	文本 普通背景 = "#FF26394B";
	文本 激活前景 = "#FFFFFFFF";
	文本 普通前景 = "#FFE1EAF1";
	概览导航.Background = 当前页面 == 0 ? 激活背景 : 普通背景;
	人员导航.Background = 当前页面 == 1 ? 激活背景 : 普通背景;
	组织导航.Background = 当前页面 == 2 ? 激活背景 : 普通背景;
	审计导航.Background = 当前页面 == 3 ? 激活背景 : 普通背景;
	概览导航.Foreground = 当前页面 == 0 ? 激活前景 : 普通前景;
	人员导航.Foreground = 当前页面 == 1 ? 激活前景 : 普通前景;
	组织导航.Foreground = 当前页面 == 2 ? 激活前景 : 普通前景;
	审计导航.Foreground = 当前页面 == 3 ? 激活前景 : 普通前景;
}

子程序 刷新当前页面() {
	整数 当前页面 = 向导当前页("管理页面");
	如果 (当前页面 == 0) {
		刷新工作概览();
	} 否则 如果 (当前页面 == 1) {
		刷新员工列表();
	} 否则 如果 (当前页面 == 2) {
		刷新组织角色();
	} 否则 {
		刷新审计列表();
	}
	设置控件文本("操作状态", "当前页面数据已刷新。");
}
