
using Microsoft.EntityFrameworkCore;

namespace WinFormsEfCoreDemo;

public partial class Form1 : Form
{
    private readonly TextBox _txtDevice = new() { Width = 150, PlaceholderText = "设备编号..." };
    private readonly TextBox _txtNote = new() { Width = 200, PlaceholderText = "点检/处理说明..." };
    private readonly Button _btnAdd = new() { Text = "添加记录" };
    private readonly Button _btnMarkOk = new() { Text = "标记已处理" };
    private readonly Button _btnDelete = new() { Text = "删除选中" };
    private readonly Button _btnRefresh = new() { Text = "刷新" };

    private readonly DataGridView _grid = new()
    {
        Dock = DockStyle.Fill,
        ReadOnly = true,
        MultiSelect = false,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
    };

    public Form1()
    {
       
        InitializeComponent();
        BuildLayout();
        WireEvents();

        // 首次启动时自动创建数据库文件和表
        //建表只是建结构，不插初始数据：表建好后里面是空的，后续靠 db.Logs.Add(...) + db.SaveChanges() 往里面写数据。
        //EnsureCreated() 只管“有库/没库”，一旦表已经建好，后面你给 MaintenanceLog 加了新属性，再启动时它不会自动给现有表加列。入门阶段最省事的做法是先删掉旧的 maintenance.db 再运行重新生成
        using var db = new LogDbContext();//：创建本次使用的 DbContext 实例（工作台/会话），用完后自动释放。
        //如果指定的 SQLite 数据库文件（如 maintenance.db）还不存在，就创建这个数据库文件，并根据 LogDbContext 登记的实体类（如 MaintenanceLog）把对应的表建出来。
        db.Database.EnsureCreated();//db.Database：从 db 上拿出与底层数据库管理相关的操作对象（比如建库、删库、查连接、执行迁移等

        RefreshGrid();
    }

    private void BuildLayout()
    {
        Text = "EF Core + SQLite 点检日志示例";
        Width = 760;
        Height = 440;
        StartPosition = FormStartPosition.CenterScreen;

        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 45,
            Padding = new Padding(8)
        };
        bar.Controls.AddRange([_txtDevice, _txtNote, _btnAdd, _btnMarkOk, _btnDelete, _btnRefresh]);

        Controls.Add(_grid);
        Controls.Add(bar);
    }

    private void WireEvents()
    {
        _btnAdd.Click += (_, _) => CreateLog();
        _btnMarkOk.Click += (_, _) => MarkSelectedResolved();
        _btnDelete.Click += (_, _) => DeleteSelectedLog();
        _btnRefresh.Click += (_, _) => RefreshGrid();
    }

    // 查（Read）
    private void RefreshGrid()
    {
        using var db = new LogDbContext();
        _grid.DataSource = db.Logs
            .AsNoTracking()//告诉 EF Core：查出来的对象只读展示，不用跟踪修改状态
            .OrderByDescending(x => x.Id)//按 Id 倒序排列（最新添加的排在最前面）
            .ToList();
    }

    // 增（Create）
    private void CreateLog()
    {
        var device = _txtDevice.Text.Trim();
        var note = _txtNote.Text.Trim();

        if (string.IsNullOrWhiteSpace(device) || string.IsNullOrWhiteSpace(note))
        {
            MessageBox.Show("请填写设备编号和处理说明。", "提示");
            return;
        }

        using var db = new LogDbContext();
        db.Logs.Add(new MaintenanceLog
        {
            DeviceCode = device,
            Note = note,
            IsResolved = false,
            CreatedAt = DateTime.Now
        });
        db.SaveChanges();

        _txtDevice.Clear();
        _txtNote.Clear();
        RefreshGrid();
    }

    // 改（Update）
    private void MarkSelectedResolved()
    {
        if (_grid.CurrentRow?.DataBoundItem is not MaintenanceLog row)
        {
            MessageBox.Show("请先选中一条记录。", "提示");
            return;
        }

        using var db = new LogDbContext();
        var entity = db.Logs.FirstOrDefault(x => x.Id == row.Id);
        if (entity == null) return;

        entity.IsResolved = true;
        db.SaveChanges();

        RefreshGrid();
    }

    // 删（Delete）
    private void DeleteSelectedLog()
    {
        if (_grid.CurrentRow?.DataBoundItem is not MaintenanceLog row)
        {
            MessageBox.Show("请先选中一条记录。", "提示");
            return;
        }

        using var db = new LogDbContext();
        var entity = db.Logs.FirstOrDefault(x => x.Id == row.Id);
        if (entity == null) return;

        db.Logs.Remove(entity);
        db.SaveChanges();

        RefreshGrid();
    }
}

// 实体类：对应数据库中的 Logs 表
public class MaintenanceLog
{
    public int Id { get; set; }
    public string DeviceCode { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public bool IsResolved { get; set; }
    public DateTime CreatedAt { get; set; }
}

// 数据库上下文：负责指定 SQLite 文件路径和表映射
public class LogDbContext : DbContext
{
    public DbSet<MaintenanceLog> Logs => Set<MaintenanceLog>();

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        // 放在程序输出目录的 maintenance.db，方便随时查看或删除重建
        //这里只写了文件名 maintenance.db，没有写盘符或完整文件夹路径，所以它是一个相对路径，
        //默认会生成在当前程序运行时的工作目录下（通常是编译输出目录，比如 bin\Debug\net10.0-windows\maintenance.db）。
        options.UseSqlite("Data Source=maintenance.db");//指定数据库类型，以及指定数据库文件的位置/连接信息。
    }
}