Imports System.Diagnostics
Imports System.Runtime.InteropServices
Imports System.Windows.Input

Public Class PageOtherTest

#Region "内存优化"

    <StructLayout(LayoutKind.Sequential)>
    Private Structure MemoryStatusEx
        Public Length As UInteger
        Public MemoryLoad As UInteger
        Public TotalPhys As ULong
        Public AvailPhys As ULong
        Public TotalPageFile As ULong
        Public AvailPageFile As ULong
        Public TotalVirtual As ULong
        Public AvailVirtual As ULong
        Public AvailExtendedVirtual As ULong
    End Structure

    <DllImport("kernel32.dll", SetLastError:=True)>
    Private Shared Function GlobalMemoryStatusEx(ByRef Buffer As MemoryStatusEx) As Boolean
    End Function

    <DllImport("psapi.dll", SetLastError:=True)>
    Private Shared Function EmptyWorkingSet(hProcess As IntPtr) As Boolean
    End Function

    <DllImport("kernel32.dll", SetLastError:=True)>
    Private Shared Function SetProcessWorkingSetSize(hProcess As IntPtr, MinSize As IntPtr, MaxSize As IntPtr) As Boolean
    End Function

    ''' <summary>
    ''' 获取当前系统的可用物理内存（字节）。
    ''' </summary>
    Public Shared Function GetAvailableMemory() As Long
        Try
            Dim Status As New MemoryStatusEx
            Status.Length = CUInt(Marshal.SizeOf(GetType(MemoryStatusEx)))
            If GlobalMemoryStatusEx(Status) Then Return CLng(Status.AvailPhys)
        Catch ex As Exception
            Logger.Warn(ex, "获取可用内存失败")
        End Try
        Return 0
    End Function

    ''' <summary>
    ''' 获取物理内存总量（字节）。
    ''' </summary>
    Public Shared Function GetTotalMemory() As Long
        Try
            Dim Status As New MemoryStatusEx
            Status.Length = CUInt(Marshal.SizeOf(GetType(MemoryStatusEx)))
            If GlobalMemoryStatusEx(Status) Then Return CLng(Status.TotalPhys)
        Catch ex As Exception
            Logger.Warn(ex, "获取内存总量失败")
        End Try
        Return 0
    End Function

    ''' <summary>
    ''' 执行内存优化。启动流程会以 ShowHint = False 在后台线程调用，因此绝不能向外抛异常，也不能卡太久。
    ''' </summary>
    Public Shared Sub MemoryOptimize(ShowHint As Boolean)
        Dim Before As Long = GetAvailableMemory()
        Dim Count As Integer = MemoryOptimizeInternal(ShowHint)
        Dim After As Long = GetAvailableMemory()
        If Not ShowHint Then Return
        If Count = 0 Then
            Hint("没有找到可以优化的进程")
            Return
        End If
        Dim Delta As Long = After - Before
        Dim Text As String = $"已整理 {Count} 个进程的工作集。{vbCrLf}可用内存：{FormatSize(Before)} → {FormatSize(After)}"
        If Delta > 0 Then Text &= $"（释放 {FormatSize(Delta)}）"
        Logger.Info($"百宝箱 内存优化：{Count} 个进程，{FormatSize(Before)} → {FormatSize(After)}")
        MyMsgBox(Text, "内存优化完成", "好")
    End Sub

    ''' <summary>
    ''' 实际执行整理，返回被处理的进程数。不会抛出异常。
    ''' </summary>
    Public Shared Function MemoryOptimizeInternal(ShowHint As Boolean) As Integer
        Dim Count As Integer = 0
        Try
            For Each Proc As Process In Process.GetProcesses()
                Try
                    '跳过占用很小的进程，省点时间
                    Dim Threshold As Long = If(ShowHint, 40L, 200L) * 1024 * 1024
                    If Proc.Id = 0 OrElse Proc.WorkingSet64 < Threshold Then Continue For
                    If EmptyWorkingSet(Proc.Handle) Then Count += 1
                Catch
                    '受保护的系统进程拿不到句柄，忽略即可
                Finally
                    Proc.Dispose()
                End Try
            Next
            Try
                Dim Self As Process = Process.GetCurrentProcess()
                SetProcessWorkingSetSize(Self.Handle, New IntPtr(-1), New IntPtr(-1))
                Self.Dispose()
            Catch
            End Try
            GC.Collect()
            GC.WaitForPendingFinalizers()
            GC.Collect()
        Catch ex As Exception
            Logger.Warn(ex, "内存优化失败")
        End Try
        Return Count
    End Function

#End Region

#Region "垃圾清理"

    Private Const RubbishExtensions As String = "*.tmp"

    ''' <summary>
    ''' 需要清理的目录列表。
    ''' </summary>
    Public Shared Function GetRubbishFolders() As List(Of String)
        Dim Result As New List(Of String)
        Try
            If PathTemp.Contains(":\") Then
                Result.Add(PathUtils.AddSlashSuffix(PathTemp & "Cache"))
                Result.Add(PathUtils.AddSlashSuffix(PathTemp & "Download"))
                Result.Add(PathUtils.AddSlashSuffix(PathTemp & "Temp"))
            End If
        Catch ex As Exception
            Logger.Warn(ex, "获取缓存目录失败")
        End Try
        Return Result.Where(Function(f) DirectoryUtils.Exists(f)).Distinct().ToList()
    End Function

    ''' <summary>
    ''' 统计可清理的垃圾体积（字节）。
    ''' </summary>
    Public Shared Function GetRubbishSize() As Long
        Dim Size As Long = 0
        For Each Folder In GetRubbishFolders()
            Size += GetFolderSize(Folder)
        Next
        Try
            For Each File In IO.Directory.EnumerateFiles(PathTemp, RubbishExtensions, IO.SearchOption.TopDirectoryOnly)
                Try
                    Size += New IO.FileInfo(File).Length
                Catch
                End Try
            Next
        Catch
        End Try
        Return Size
    End Function

    Private Shared Function GetFolderSize(Folder As String) As Long
        Dim Size As Long = 0
        Try
            For Each File In IO.Directory.EnumerateFiles(Folder, "*", IO.SearchOption.AllDirectories)
                Try
                    Size += New IO.FileInfo(File).Length
                Catch
                End Try
            Next
        Catch
        End Try
        Return Size
    End Function

    ''' <summary>
    ''' 清理垃圾，返回实际释放的字节数。不会弹出任何提示。
    ''' </summary>
    Public Shared Function ClearRubbish() As Long
        Dim Freed As Long = GetRubbishSize()
        For Each Folder In GetRubbishFolders()
            Try
                IO.Directory.Delete(Folder, True)
            Catch ex As Exception
                Logger.Warn(ex, $"清理目录失败：{Folder}")
            End Try
        Next
        Try
            For Each File In IO.Directory.EnumerateFiles(PathTemp, RubbishExtensions, IO.SearchOption.TopDirectoryOnly)
                Try
                    IO.File.Delete(File)
                Catch
                End Try
            Next
        Catch
        End Try
        '把缓存目录建回来，免得之后下载时找不到
        Try
            DirectoryUtils.Create(PathTemp & "Cache\")
        Catch
        End Try
        Logger.Info($"百宝箱 清理垃圾：释放 {FormatSize(Freed)}")
        Return Freed
    End Function

    ''' <summary>
    ''' 清理垃圾（带确认与结果提示）。
    ''' </summary>
    Public Shared Sub RubbishClear()
        Dim Size As Long = GetRubbishSize()
        If Size < 1024 Then
            Hint("没有需要清理的垃圾")
            Return
        End If
        If MyMsgBox($"发现可清理的缓存与临时文件 {FormatSize(Size)}。{vbCrLf}清理不会影响已经安装好的游戏，是否继续？",
                    "清理垃圾", "清理", "取消") = 2 Then Return
        Dim Freed As Long = ClearRubbish()
        MyMsgBox($"清理完成，释放了 {FormatSize(Freed)}。", "清理垃圾", "好")
    End Sub

#End Region

#Region "今日人品"

    ''' <summary>
    ''' 计算今天的人品值（0 ~ 100）。同一天、同一台机器结果固定。
    ''' </summary>
    Public Shared Function GetJrrpScore() As Integer
        Dim Seed As String = Date.Now.ToString("yyyyMMdd") & "|" & Environment.MachineName
        'VB.NET 默认开启整数溢出检查，32 位 Integer 乘 31 会触发 System.OverflowException，改用 64 位 Long 计算
        Dim Hash As Long = 17L
        For Each C As Char In Seed
            Hash = (Hash * 31L + CLng(AscW(C))) And &H7FFFFFFFL
        Next
        Return CInt(Hash Mod 101L)
    End Function

    Public Shared Function GetJrrpComment(Score As Integer) As String
        Select Case True
            Case Score >= 95 : Return "今天手气逆天，建议直接开新档"
            Case Score >= 85 : Return "状态不错，下矿记得带水"
            Case Score >= 70 : Return "稳中向好，红石一次点亮"
            Case Score >= 55 : Return "普普通通，适合整理箱子"
            Case Score >= 40 : Return "有点磕绊，进地狱前先存档"
            Case Score >= 20 : Return "建议今天只玩创造模式"
            Case Else : Return "别下矿了，去把整合包理一理吧"
        End Select
    End Function

    Public Shared Sub Jrrp()
        Dim Score As Integer = GetJrrpScore()
        MyMsgBox($"今日人品：{Score} / 100{vbCrLf}{GetJrrpComment(Score)}", "今日人品", "好")
    End Sub

#End Region

#Region "自定义下载"

    ''' <summary>
    ''' 用 PCL 的多线程下载引擎下载任意直链。
    ''' </summary>
    ''' <param name="Folder">目标文件夹，留空则使用 PCL 目录下的 Downloads。</param>
    Public Shared Sub StartCustomDownload(Url As String, FileName As String, Optional Folder As String = Nothing)
        Url = If(Url, "").Trim()
        FileName = If(FileName, "").Trim()
        If Url = "" Then
            Hint("请先填入下载链接！")
            Return
        End If
        If Not (Url.StartsWithF("http://", True) OrElse Url.StartsWithF("https://", True)) Then
            Hint("下载链接需要以 http:// 或 https:// 开头！")
            Return
        End If
        If FileName = "" Then
            Try
                FileName = Uri.UnescapeDataString(Url.Split("?"c)(0).Split("/"c).Last)
            Catch
            End Try
            If String.IsNullOrWhiteSpace(FileName) Then FileName = "download_" & Date.Now.ToString("yyyyMMddHHmmss") & ".bin"
        End If
        For Each C As Char In IO.Path.GetInvalidFileNameChars()
            FileName = FileName.Replace(C, "_"c)
        Next
        If Folder = "" OrElse Folder Is Nothing Then Folder = Paths.Base & "PCL\Downloads\"
        If Not Folder.EndsWithF("\") Then Folder &= "\"
        Dim Target As String = Folder & FileName
        RunInNewThread(
            Sub()
                Try
                    DirectoryUtils.Create(Folder)
                    NetDownloadByLoader(Url, Target)
                    Logger.Info($"百宝箱 自定义下载完成：{Target}")
                    Hint("下载完成：" & FileName)
                Catch ex As Exception
                    ex.ThrowIfCanceled()
                    Logger.Error(ex, "百宝箱 自定义下载失败")
                    Hint("下载失败：" & ex.Message)
                End Try
            End Sub, "百宝箱 自定义下载")
    End Sub

    Public Shared Function GetDownloadFolder() As String
        Return Paths.Base & "PCL\Downloads\"
    End Function

#End Region

#Region "存档备份（fork.17）"

    ''' <summary>
    ''' 把当前选中版本的 saves 目录压成 zip 放到 PCL\SaveBackups\，并只保留最近 Keep 份。
    ''' 出错只记日志不抛异常；返回生成的 zip 路径，失败返回 Nothing。
    ''' </summary>
    Public Shared Function BackupSaves(ShowHint As Boolean, Optional Keep As Integer = 5) As String
        Try
            Dim Instance As McInstance = McInstanceSelected
            If Instance Is Nothing Then
                If ShowHint Then Hint("请先在主页选择一个版本，再备份存档")
                Return Nothing
            End If
            Dim SavesDir As String = Instance.PathIndie & "saves\"
            If Not DirectoryUtils.Exists(SavesDir) Then
                If ShowHint Then Hint("这个版本还没有存档目录，没什么可备份的")
                Return Nothing
            End If
            Dim BackupDir As String = Paths.Base & "PCL\SaveBackups\"
            DirectoryUtils.Create(BackupDir)
            Dim SafeName As String = Instance.Name
            For Each C As Char In IO.Path.GetInvalidFileNameChars()
                SafeName = SafeName.Replace(C, "_"c)
            Next
            Dim ZipPath As String = BackupDir & SafeName & "-" & Date.Now.ToString("yyyyMMdd-HHmmss") & ".zip"
            FileUtils.CreateZipFromDirectory(ZipPath, SavesDir)
            Logger.Info("百宝箱 存档备份完成：" & ZipPath)
            '只保留最近 Keep 份
            Try
                Dim OldFiles As String() = IO.Directory.GetFiles(BackupDir, SafeName & "-*.zip")
                If OldFiles.Length > Keep Then
                    Dim DeleteList As List(Of String) = OldFiles.OrderByDescending(Function(F) IO.File.GetLastWriteTime(F)).Skip(Keep).ToList()
                    For Each F As String In DeleteList
                        Try
                            IO.File.Delete(F)
                        Catch
                        End Try
                    Next
                End If
            Catch ex As Exception
                Logger.Warn(ex, "清理旧存档备份失败")
            End Try
            If ShowHint Then MyMsgBox("存档已备份到：" & vbCrLf & ZipPath, "备份存档", "好")
            Return ZipPath
        Catch ex As Exception
            Logger.Warn(ex, "备份存档失败")
            If ShowHint Then Hint("备份存档失败：" & ex.Message, HintType.Red)
            Return Nothing
        End Try
    End Function

#End Region

#Region "诊断日志打包（fork.17）"

    ''' <summary>
    ''' 把 PCL 日志、当前版本的游戏日志与系统信息打成一个 zip。返回 zip 路径，失败返回 Nothing。
    ''' </summary>
    Public Shared Function PackDiagnostics() As String
        Dim PackDir As String = PathTemp & "Diagnostic\"
        Try
            DirectoryUtils.Delete(PackDir)
            DirectoryUtils.Create(PackDir)
            'PCL 日志
            Dim PclDir As String = Paths.Base & "PCL\"
            If DirectoryUtils.Exists(PclDir) Then
                For Each F As String In IO.Directory.GetFiles(PclDir, "Log*.txt")
                    Try
                        IO.File.Copy(F, PackDir & "PCL-" & IO.Path.GetFileName(F), True)
                    Catch
                    End Try
                Next
                If IO.File.Exists(PclDir & "LatestLaunch.bat") Then
                    Try
                        IO.File.Copy(PclDir & "LatestLaunch.bat", PackDir & "LatestLaunch.bat", True)
                    Catch
                    End Try
                End If
            End If
            '当前版本的游戏日志
            Dim Instance As McInstance = McInstanceSelected
            If Instance IsNot Nothing Then
                Try
                    Dim Indie As String = Instance.PathIndie
                    For Each LogName As String In {"logs\latest.log", "logs\debug.log"}
                        If IO.File.Exists(Indie & LogName) Then
                            Try
                                IO.File.Copy(Indie & LogName, PackDir & "MC-" & IO.Path.GetFileName(LogName), True)
                            Catch
                            End Try
                        End If
                    Next
                    Dim CrashDir As String = Indie & "crash-reports\"
                    If DirectoryUtils.Exists(CrashDir) Then
                        Dim LatestCrash As String = IO.Directory.GetFiles(CrashDir, "*.txt").OrderByDescending(Function(F) IO.File.GetLastWriteTime(F)).FirstOrDefault()
                        If LatestCrash IsNot Nothing Then IO.File.Copy(LatestCrash, PackDir & "MC-" & IO.Path.GetFileName(LatestCrash), True)
                    End If
                Catch ex As Exception
                    Logger.Warn(ex, "收集游戏日志失败")
                End Try
            End If
            '系统信息
            Dim Info As New System.Text.StringBuilder
            Info.AppendLine("PCL 版本：" & VersionDisplay & " (2.99.1.1-fork.17)")
            Info.AppendLine("系统：" & Environment.OSVersion.VersionString & "（64 位进程：" & Environment.Is64BitProcess & "）")
            Info.AppendLine("CPU 线程数：" & Environment.ProcessorCount)
            Info.AppendLine("物理内存：" & FormatSize(GetTotalMemory()) & "，可用：" & FormatSize(GetAvailableMemory()))
            Info.AppendLine("当前版本：" & If(Instance Is Nothing, "（未选择）", Instance.Name))
            Info.AppendLine("打包时间：" & Date.Now.ToString("yyyy-MM-dd HH:mm:ss"))
            FileUtils.Write(PackDir & "系统信息.txt", Info.ToString())
            '打包
            Dim ZipPath As String = Paths.Base & "PCL\Diagnostic-" & Date.Now.ToString("yyyyMMdd-HHmmss") & ".zip"
            FileUtils.CreateZipFromDirectory(ZipPath, PackDir)
            DirectoryUtils.Delete(PackDir)
            Logger.Info("百宝箱 诊断日志已打包：" & ZipPath)
            Return ZipPath
        Catch ex As Exception
            Logger.Warn(ex, "打包诊断日志失败")
            Try
                DirectoryUtils.Delete(PackDir)
            Catch
            End Try
            Return Nothing
        End Try
    End Function

#End Region

#Region "Windows 游戏模式（fork.17）"

    Private Const GameBarRegPath As String = "Software\Microsoft\GameBar"

    Public Shared Function IsGameModeEnabled() As Boolean
        Try
            Using Key As Microsoft.Win32.RegistryKey = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(GameBarRegPath)
                If Key Is Nothing Then Return True
                Dim V As Object = Key.GetValue("AutoGameModeEnabled")
                If V Is Nothing Then Return True
                Return CInt(V) <> 0
            End Using
        Catch ex As Exception
            Logger.Warn(ex, "读取 Windows 游戏模式状态失败")
            Return False
        End Try
    End Function

    Public Shared Function SetGameModeEnabled(Enabled As Boolean) As Boolean
        Try
            Dim Value As Integer = If(Enabled, 1, 0)
            Using Key As Microsoft.Win32.RegistryKey = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(GameBarRegPath)
                If Key Is Nothing Then Return False
                Key.SetValue("AutoGameModeEnabled", Value, Microsoft.Win32.RegistryValueKind.Dword)
                Key.SetValue("AllowAutoGameMode", Value, Microsoft.Win32.RegistryValueKind.Dword)
            End Using
            Logger.Info("Windows 游戏模式已" & If(Enabled, "开启", "关闭"))
            Return True
        Catch ex As Exception
            Logger.Warn(ex, "设置 Windows 游戏模式失败")
            Return False
        End Try
    End Function

#End Region

#Region "最近启动（fork.17）"

    Public Shared Sub AddLaunchHistory(VersionName As String)
        Try
            Dim Lines As New List(Of String)
            Dim Raw As String = If(Settings.Get(Of String)("LaunchHistory"), "")
            If Raw <> "" Then Lines.AddRange(Raw.Split("|"c))
            Lines.Insert(0, Date.Now.ToString("MM-dd HH:mm") & "  " & If(VersionName, "未知版本").Replace("|", "/"))
            If Lines.Count > 10 Then Lines = Lines.Take(10).ToList()
            Settings.Set("LaunchHistory", String.Join("|", Lines))
        Catch ex As Exception
            Logger.Warn(ex, "记录启动历史失败")
        End Try
    End Sub

#End Region

#Region "随机文本"

    Private Shared ReadOnly Caves As String() = {
        "这大概是特性，不是 Bug。",
        "删掉 .minecraft 能解决 90% 的问题，剩下 10% 会变得更糟。",
        "整合包作者说兼容，意思是他只在自己的电脑上试过。",
        "内存给 2G 还装 200 个模组，属于行为艺术。",
        "崩溃日志最后一行往往不是原因，第一行才是。"
    }

    Private Shared ReadOnly Hints As String() = {
        "试试在设置里把下载线程调高一点，速度会明显不一样。",
        "模组下载慢的时候，换一个下载源比反复重试有用得多。",
        "启动失败先看日志，里面通常写着缺哪个库。",
        "Java 版本不对是启动失败的头号原因。",
        "给游戏分配的内存别超过物理内存的一半。"
    }

    Private Shared ReadOnly PresetHints As String() = {
        "光影吃的是显卡，模组吃的是内存和 CPU。",
        "整合包卡顿先看是不是内存给少了。",
        "同一台电脑上装两份 Java 8 容易互相打架。",
        "PCL 的缓存清一清，有时候能救回下载卡住的版本。"
    }

    Private Shared Function PickRandom(Source As String()) As String
        If Source.Length = 0 Then Return ""
        Return Source(New Random().Next(0, Source.Length))
    End Function

    Public Shared Function GetRandomCave() As String
        Return PickRandom(Caves)
    End Function

    Public Shared Function GetRandomHint() As String
        Return PickRandom(Hints)
    End Function

    Public Shared Function GetRandomPresetHint() As String
        Return PickRandom(PresetHints)
    End Function

    Private Shared ReadOnly MascotLines As String() = {
        "老师，今天也要好好启动游戏哦～",
        "百宝箱里的东西都可以放心点，不会弄坏存档的。",
        "存档保护打开了吗？没开的话，现在去启动设置里勾一下。",
        "卡顿的话，先试试帧率深度加速，再考虑换电脑也不迟。",
        "老师又在翻百宝箱了，是不是该去写作业了？",
        "下载慢的话，用「测一下三个节点的延迟」挑个最快的。",
        "阿罗娜会一直在这里陪老师启动游戏的。",
        "崩了就打包诊断日志，别只截图，日志里什么都有。",
        "内存别给太满哦，留一点给系统，老师。",
        "偷偷告诉老师：最近启动记录里能看到你昨天几点睡的呢。"
    }

    Public Shared Function GetRandomMascotLine() As String
        Return PickRandom(MascotLines)
    End Function

#End Region

#Region "工具函数"

    Public Shared Function FormatSize(Bytes As Long) As String
        If Bytes >= 1024L * 1024 * 1024 Then Return (Bytes / 1024.0 / 1024.0 / 1024.0).ToString("0.0") & " GB"
        If Bytes >= 1024L * 1024 Then Return (Bytes / 1024.0 / 1024.0).ToString("0.0") & " MB"
        If Bytes >= 1024 Then Return (Bytes / 1024.0).ToString("0.0") & " KB"
        Return Bytes & " B"
    End Function

#End Region

#Region "页面事件"

    Private Sub BtnMemory_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnMemory.Click
        BtnMemory.IsEnabled = False
        LabMemory.Text = "正在优化……"
        RunInNewThread(
            Sub()
                Dim Before As Long = GetAvailableMemory()
                Dim Count As Integer = MemoryOptimizeInternal(True)
                Dim After As Long = GetAvailableMemory()
                RunInUi(
                    Sub()
                        LabMemory.Text = $"已整理 {Count} 个进程：{FormatSize(Before)} → {FormatSize(After)}"
                        BtnMemory.IsEnabled = True
                    End Sub)
            End Sub, "百宝箱 内存优化")
    End Sub

    Private Sub BtnClear_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnClear.Click
        BtnClear.IsEnabled = False
        LabClear.Text = "正在扫描……"
        RunInNewThread(
            Sub()
                Dim Size As Long = GetRubbishSize()
                RunInUi(
                    Sub()
                        If Size < 1024 Then
                            LabClear.Text = "很干净，没有可清理的垃圾"
                            BtnClear.IsEnabled = True
                            Return
                        End If
                        If MyMsgBox($"发现可清理的缓存与临时文件 {FormatSize(Size)}。{vbCrLf}清理不会影响已经安装好的游戏，是否继续？",
                                    "清理垃圾", "清理", "取消") = 2 Then
                            LabClear.Text = "已取消"
                            BtnClear.IsEnabled = True
                            Return
                        End If
                        LabClear.Text = "正在清理……"
                        RunInNewThread(
                            Sub()
                                Dim Freed As Long = ClearRubbish()
                                RunInUi(
                                    Sub()
                                        LabClear.Text = $"清理完成，释放了 {FormatSize(Freed)}"
                                        BtnClear.IsEnabled = True
                                    End Sub)
                            End Sub, "百宝箱 清理垃圾")
                    End Sub)
            End Sub, "百宝箱 扫描垃圾")
    End Sub

    Private Sub BtnJrrp_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnJrrp.Click
        Dim Score As Integer = GetJrrpScore()
        LabJrrp.Text = $"今日人品 {Score} / 100 —— {GetJrrpComment(Score)}"
    End Sub

    Private Sub BtnDownload_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnDownload.Click
        LabDownload.Text = "已交给下载引擎，进度见主界面下方……"
        StartCustomDownload(TextDownloadUrl.Text, TextDownloadName.Text)
    End Sub

    Private Sub BtnOpenLog_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnOpenLog.Click
        OpenExplorer(Paths.BaseThenName)
    End Sub

    Private Sub BtnOpenCache_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnOpenCache.Click
        OpenExplorer(PathTemp)
    End Sub

    Private Sub BtnOpenConfig_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnOpenConfig.Click
        OpenExplorer(Paths.AppDataThenName)
    End Sub

    'fork.17：页面载入时刷新状态
    Private Sub PageOtherTest_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded
        RefreshHistory()
        RefreshGameModeState()
    End Sub

    '=== 存档备份 ===
    Private Sub BtnBackupSaves_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnBackupSaves.Click
        If Not BtnBackupSaves.IsEnabled Then Return
        BtnBackupSaves.IsEnabled = False
        LabBackup.Text = "正在备份……"
        RunInNewThread(
            Sub()
                Dim Zip As String = BackupSaves(False)
                RunInUi(
                    Sub()
                        If Zip Is Nothing Then
                            LabBackup.Text = "没有可备份的存档（先选一个版本）"
                        Else
                            LabBackup.Text = "已备份：" & IO.Path.GetFileName(Zip)
                        End If
                        BtnBackupSaves.IsEnabled = True
                    End Sub)
            End Sub, "百宝箱 备份存档")
    End Sub

    Private Sub BtnOpenBackup_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnOpenBackup.Click
        Dim Dir As String = Paths.Base & "PCL\SaveBackups\"
        Try
            DirectoryUtils.Create(Dir)
        Catch
        End Try
        OpenExplorer(Dir)
    End Sub

    '=== 诊断日志打包 ===
    Private Sub BtnPackDiag_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnPackDiag.Click
        If Not BtnPackDiag.IsEnabled Then Return
        BtnPackDiag.IsEnabled = False
        LabDiag.Text = "正在打包……"
        RunInNewThread(
            Sub()
                Dim Zip As String = PackDiagnostics()
                RunInUi(
                    Sub()
                        If Zip Is Nothing Then
                            LabDiag.Text = "打包失败，已写入日志"
                        Else
                            LabDiag.Text = "已打包：" & IO.Path.GetFileName(Zip)
                            Try
                                OpenExplorer(Zip)
                            Catch
                            End Try
                        End If
                        BtnPackDiag.IsEnabled = True
                    End Sub)
            End Sub, "百宝箱 打包诊断日志")
    End Sub

    '=== Windows 游戏模式 ===
    Private Sub RefreshGameModeState()
        LabGameMode.Text = If(IsGameModeEnabled(), "当前状态：已开启", "当前状态：未开启")
    End Sub

    Private Sub BtnGameModeOn_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnGameModeOn.Click
        If SetGameModeEnabled(True) Then
            RefreshGameModeState()
            Hint("已开启 Windows 游戏模式", HintType.Green)
        Else
            Hint("开启失败，请查看日志", HintType.Red)
        End If
    End Sub

    Private Sub BtnGameModeOff_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnGameModeOff.Click
        If SetGameModeEnabled(False) Then
            RefreshGameModeState()
            Hint("已关闭 Windows 游戏模式")
        Else
            Hint("关闭失败，请查看日志", HintType.Red)
        End If
    End Sub

    '=== 最近启动 ===
    Private Sub RefreshHistory()
        Try
            Dim Raw As String = If(Settings.Get(Of String)("LaunchHistory"), "")
            If String.IsNullOrEmpty(Raw) Then
                LabHistory.Text = "暂无记录，启动一次游戏就会出现在这里"
            Else
                LabHistory.Text = String.Join(vbCrLf, Raw.Split("|"c))
            End If
        Catch ex As Exception
            Logger.Warn(ex, "读取启动历史失败")
        End Try
    End Sub

    Private Sub BtnClearHistory_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnClearHistory.Click
        Settings.Set("LaunchHistory", "")
        RefreshHistory()
        Hint("已清空最近启动记录")
    End Sub

    '=== 快捷目录 ===
    Private Sub OpenInstanceDir(Relative As String, DirName As String)
        Dim Instance As McInstance = McInstanceSelected
        If Instance Is Nothing Then
            Hint("请先在主页选择一个版本")
            Return
        End If
        Dim Dir As String = Instance.PathIndie & Relative
        If Not DirectoryUtils.Exists(Dir) Then
            Hint("这个版本还没有「" & DirName & "」目录，先进游戏生成一个吧")
            Return
        End If
        OpenExplorer(Dir)
    End Sub

    Private Sub BtnOpenGameDir_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnOpenGameDir.Click
        OpenInstanceDir("", "游戏")
    End Sub

    Private Sub BtnOpenSaves_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnOpenSaves.Click
        OpenInstanceDir("saves\", "存档")
    End Sub

    Private Sub BtnOpenScreenshots_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnOpenScreenshots.Click
        OpenInstanceDir("screenshots\", "截图")
    End Sub

    '=== 看板娘彩蛋 ===
    Private Sub Mascot_Click(sender As Object, e As MouseButtonEventArgs)
        Hint(GetRandomMascotLine(), HintType.Blue, False)
    End Sub

    '=== 三合一智能换端（fork.21）===
    Private FusionConvertRunning As Boolean = False
    Private Sub BtnFusionConvert_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnFusionConvert.Click
        If FusionConvertRunning Then Return
        Dim Instance As McInstance = McInstanceSelected
        If Instance Is Nothing Then
            Hint("请先在主页选择一个版本", HintType.Blue)
            Return
        End If
        FusionConvertRunning = True
        BtnFusionConvert.IsEnabled = False
        LabFusionConvert.Text = "正在扫描 mods\ 并反查 Modrinth……"
        RunInNewThread(Sub()
                           Dim Report = ModFusion.AutoConvertInstanceMods(Instance,
                               Sub(Msg) RunInUi(Sub() LabFusionConvert.Text = Msg))
                           RunInUi(Sub()
                                       FusionConvertRunning = False
                                       BtnFusionConvert.IsEnabled = True
                                       LabFusionConvert.Text = Report.ShortSummary()
                                       Dim Detail = String.Join(vbCrLf, Report.Details.Take(25))
                                       If Report.Details.Count > 25 Then Detail += vbCrLf & $"……共 {Report.Details.Count} 条"
                                       If Report.Converted > 0 OrElse Report.DependenciesAdded > 0 Then
                                           Hint($"智能换端完成：{Report.ShortSummary()}", HintType.Green)
                                       Else
                                           Hint($"智能换端检查完成：{Report.ShortSummary()}", HintType.Blue)
                                       End If
                                       If Report.Details.Any Then
                                           MyMsgBox(Report.ShortSummary() & vbCrLf & vbCrLf & Detail, "三合一智能换端报告")
                                       End If
                                   End Sub)
                       End Sub, "Toolbox Fusion Convert")
    End Sub

    Private Sub BtnOpenFusionBackup_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnOpenFusionBackup.Click
        OpenInstanceDir("mods\.fusion_backup\", "换端备份")
    End Sub

#End Region

End Class
