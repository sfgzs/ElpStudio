引用 main;
引用 MainForm;
引用 ImageLab;
引用 Game2DLab;
引用 QuizLab;
引用 SimulationLab;

子程序 总取长度(数组) {
    整数 结果 = 0;
    遍历(文本 项 在 数组) { 结果++; }
    返回 结果;
}

子程序 总初始化() {
    设置控件文本("总清单", "1) ImageViewerLab\n2) MediaAnnotationDemo\n3) OpenCvImageProcessing\n4) CrystalRescue2D\n5) MarsMazeQuest\n6) MarsGreenhouseLab\n7) StarWordQuest\n8) ArithmeticBlitz");
    设置控件文本("总状态", "已加载 4 个子窗口、8 个已并入案例；全部离线运行。");
}

子程序 总打开一() { 总当前子窗 = "ImageLab"; ImageLab.窗口打开; }
子程序 总打开二() { 总当前子窗 = "Game2DLab"; Game2DLab.窗口打开; }
子程序 总打开三() { 总当前子窗 = "QuizLab"; QuizLab.窗口打开; }
子程序 总打开四() { 总当前子窗 = "SimulationLab"; SimulationLab.窗口打开; }

