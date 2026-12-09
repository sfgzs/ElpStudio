using System.Windows.Media;

namespace EplStudio.App;

internal static class ToolboxIconCatalog
{
    private static readonly Geometry Button = Create("M3,5 H21 V19 H3 Z", "M7,12 H17");
    private static readonly Geometry Label = Create("M4,6 H20", "M4,12 H16", "M4,18 H19");
    private static readonly Geometry TextBox = Create("M3,5 H21 V19 H3 Z", "M6,12 H15");
    private static readonly Geometry MultilineTextBox = Create("M3,4 H21 V20 H3 Z", "M6,9 H18", "M6,12 H16", "M6,15 H18");
    private static readonly Geometry PasswordBox = Create("M5,10 H19 V20 H5 Z", "M8,10 V7 A4,4 0 0 1 16,7 V10", "M12,13 V17");
    private static readonly Geometry CheckBox = Create("M4,4 H20 V20 H4 Z", "M7,12 L10,15 L17,8");
    private static readonly Geometry RadioButton = Create("M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z", "M9,9 A3,3 0 1 0 15,9 A3,3 0 1 0 9,9 Z");
    private static readonly Geometry ToggleButton = Create("M3,6 H21 V18 H3 Z", "M14,8 A4,4 0 1 0 14,16 A4,4 0 1 0 14,8 Z");
    private static readonly Geometry ComboBox = Create("M3,5 H21 V19 H3 Z", "M15,10 L17,13 L19,10");
    private static readonly Geometry ListBox = Create("M4,3 H20 V21 H4 Z", "M7,8 H17", "M7,12 H17", "M7,16 H14");
    private static readonly Geometry ListView = Create("M4,3 H20 V21 H4 Z", "M8,3 V21", "M4,9 H20", "M4,15 H20");
    private static readonly Geometry DataGrid = Create("M3,4 H21 V20 H3 Z", "M3,10 H21", "M3,15 H21", "M10,4 V20", "M16,4 V20");
    private static readonly Geometry DatabaseTable = Create("M4,5 C4,3.5 8,2 12,2 C16,2 20,3.5 20,5 C20,6.5 16,8 12,8 C8,8 4,6.5 4,5 Z", "M4,5 V18 C4,19.5 8,21 12,21 C16,21 20,19.5 20,18 V5", "M4,11 C4,12.5 8,14 12,14 C16,14 20,12.5 20,11");
    private static readonly Geometry TreeView = Create("M6,4 V20", "M6,7 H12", "M6,12 H17", "M6,17 H14", "M12,7 V12", "M17,12 V17");
    private static readonly Geometry Slider = Create("M3,12 H21", "M8,8 A4,4 0 1 0 8,16 A4,4 0 1 0 8,8 Z");
    private static readonly Geometry ProgressBar = Create("M3,7 H21 V17 H3 Z", "M5,9 H13 V15 H5 Z");
    private static readonly Geometry DatePicker = Create("M4,5 H20 V20 H4 Z", "M4,9 H20", "M8,3 V7", "M16,3 V7", "M8,13 H11", "M14,13 H17");
    private static readonly Geometry Calendar = Create("M3,5 H21 V21 H3 Z", "M3,10 H21", "M8,5 V2", "M16,5 V2", "M8,14 H10", "M14,14 H16", "M8,18 H10");
    private static readonly Geometry Image = Create("M3,4 H21 V20 H3 Z", "M5,17 L10,11 L13,14 L16,10 L20,16", "M16,8 A1.5,1.5 0 1 0 16,5 A1.5,1.5 0 1 0 16,8 Z");
    private static readonly Geometry GroupBox = Create("M3,7 H8 M16,7 H21 V20 H3 V7", "M8,4 H16 V8 H8 Z");
    private static readonly Geometry Expander = Create("M5,7 H19", "M5,12 H19", "M5,17 H19", "M3,5 L6,8 L9,5");
    private static readonly Geometry Separator = Create("M3,12 H21", "M6,8 V16", "M18,8 V16");
    private static readonly Geometry Communication = Create("M5,12 A3,3 0 1 0 5,6 A3,3 0 1 0 5,12 Z", "M19,18 A3,3 0 1 0 19,12 A3,3 0 1 0 19,18 Z", "M8,8 L16,14", "M8,10 L16,16");
    private static readonly Geometry TcpServer = Create("M4,4 H20 V20 H4 Z", "M8,8 H16", "M8,12 H16", "M8,16 H13");
    private static readonly Geometry TcpClient = Create("M4,12 H18", "M13,7 L18,12 L13,17", "M5,5 A2,2 0 1 0 5,9 A2,2 0 1 0 5,5 Z", "M5,15 A2,2 0 1 0 5,19 A2,2 0 1 0 5,15 Z");
    private static readonly Geometry SerialPort = Create("M4,8 H20 V16 H4 Z", "M7,8 V5 H17 V8", "M8,12 H9", "M12,12 H13", "M16,12 H17", "M7,16 V19 H17 V16");
    private static readonly Geometry CanBus = Create("M4,5 H20 V19 H4 Z", "M7,9 H17", "M7,13 H11", "M13,13 H17", "M7,16 H17");
    private static readonly Geometry Modbus = Create("M4,4 H20 V20 H4 Z", "M8,8 H16 V12 H8 Z", "M8,15 H16", "M12,12 V17");
    private static readonly Geometry OpenCv = Create("M12,3 A9,9 0 1 0 12,21 A9,9 0 1 0 12,3 Z", "M6,17 L10,11 L13,14 L17,8 L20,13");
    private static readonly Geometry CameraCapture = Create("M3,7 H7 L9,4 H15 L17,7 H21 V19 H3 Z", "M12,9 A3,3 0 1 0 12,15 A3,3 0 1 0 12,9 Z");
    private static readonly Geometry Timer = Create("M12,4 A8,8 0 1 0 12,20 A8,8 0 1 0 12,4 Z", "M12,8 V12 L15,14", "M9,2 H15");
    private static readonly Geometry FileWatcher = Create("M5,3 H15 L19,7 V21 H5 Z", "M15,3 V7 H19", "M8,12 H16", "M8,16 H14");

    public static Geometry Get(string type) => type switch
    {
        "Button" => Button,
        "Label" => Label,
        "TextBox" => TextBox,
        "MultilineTextBox" => MultilineTextBox,
        "PasswordBox" => PasswordBox,
        "CheckBox" => CheckBox,
        "RadioButton" => RadioButton,
        "ToggleButton" => ToggleButton,
        "ComboBox" => ComboBox,
        "ListBox" => ListBox,
        "ListView" => ListView,
        "DataGrid" => DataGrid,
        "DatabaseTable" => DatabaseTable,
        "DatabaseConnection" => DatabaseTable,
        "TreeView" => TreeView,
        "Slider" => Slider,
        "ProgressBar" => ProgressBar,
        "DatePicker" => DatePicker,
        "Calendar" => Calendar,
        "Image" => Image,
        "GroupBox" => GroupBox,
        "Expander" => Expander,
        "Separator" => Separator,
        "CipCommunication" => Communication,
        "TcpServer" => TcpServer,
        "TcpClient" => TcpClient,
        "SerialPort" => SerialPort,
        "CanBus" => CanBus,
        "Modbus" => Modbus,
        "OpenCV" => OpenCv,
        "CameraCapture" => CameraCapture,
        "Timer" => Timer,
        "FileWatcher" => FileWatcher,
        _ => Button,
    };

    private static Geometry Create(params string[] figures)
    {
        var group = new GeometryGroup();
        foreach (string figure in figures)
            group.Children.Add(Geometry.Parse(figure));
        group.Freeze();
        return group;
    }
}
