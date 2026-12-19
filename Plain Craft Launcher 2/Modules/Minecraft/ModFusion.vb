Public Module ModFusion

    Public Const FusionMarkerFileName As String = "pcl_fusion.json"

    ''' <summary>
    ''' 多加载器融合方案枚举。
    ''' </summary>
    Public Enum FusionLoaderMode
        None = 0
        ''' <summary>Sinytra Connector：1.20.1 用 Forge 底座，1.21+ 用 NeoForge 底座，自动拉取 FFAPI / Extras / Launchpad 等必选依赖。</summary>
        Connector = 1
        ''' <summary>Kilt：Fabric 底座加载 Forge/NeoForge 模组，自动拉取 Fabric API / Fabric Language Kotlin 等必选依赖。</summary>
        Kilt = 2
        ''' <summary>全高版本智能融合（1.20.1 ~ 26.x+ 全覆盖）：支持原生 Connector/FFAPI+Launchpad 时自动带上；全部高版本均启用启动前/一键异端模组自动换端。</summary>
        Smart = 3
    End Enum

    ''' <summary>
    ''' 融合方案需要自动下载进 mods/ 的单个组件描述。
    ''' </summary>
    Public Class FusionModItem
        Public ProjectId As String
        Public ProjectSlug As String
        Public DisplayName As String
        Public VersionNumber As String
        Public FileName As String
        Public DownloadUrl As String
        Public Sha1 As String
        Public Size As Long
        Public IsOptional As Boolean = False

        ''' <summary>
        ''' 转为 PCL 原生 NetFile（自动附带 MCIM 镜像源与 SHA-1 校验）。
        ''' </summary>
        Public Function ToNetFile(ModsTempFolder As String) As NetFile
            Dim Urls As New List(Of String)
            Dim MirrorUrl As String = DlSourceModGet(DownloadUrl)
            If Settings.Get(Of Integer)("ToolDownloadMod") = 0 AndAlso MirrorUrl <> DownloadUrl Then
                Urls.Add(MirrorUrl)
                Urls.Add(DownloadUrl)
            Else
                Urls.Add(DownloadUrl)
                If MirrorUrl <> DownloadUrl Then Urls.Add(MirrorUrl)
            End If
            Dim Checker As FileChecker = Nothing
            If Not String.IsNullOrEmpty(Sha1) Then
                Checker = New FileChecker With {.Hash = Sha1}
                If Size > 0 Then Checker.ActualSize = Size
            ElseIf Size > 0 Then
                Checker = New FileChecker With {.ActualSize = Size}
            End If
            Return New NetFile(Urls, Path.Combine(ModsTempFolder, FileName), Checker, SimulateBrowserHeaders:=True)
        End Function
    End Class

    ''' <summary>
    ''' 单个 MC 版本上的某种融合方案解析结果。
    ''' </summary>
    Public Class FusionBundle
        Public Mode As FusionLoaderMode = FusionLoaderMode.None
        Public Supported As Boolean = False
        ''' <summary>底座加载器名称："Forge" / "NeoForge" / "Fabric"。</summary>
        Public BaseLoader As String = Nothing
        Public Mods As New List(Of FusionModItem)
        Public Note As String = Nothing
        Public ErrorMessage As String = Nothing

        Public Function SummaryText() As String
            If Not Supported Then
                If Not String.IsNullOrEmpty(ErrorMessage) Then Return ErrorMessage
                Return If(Note, "当前 Minecraft 版本暂不支持")
            End If
            If Mods Is Nothing OrElse Mods.Count = 0 Then
                Return BaseLoader & " 底座 + 启动前/一键异端模组自动换端"
            End If
            Dim Names = Mods.Select(Function(m) m.DisplayName & If(String.IsNullOrEmpty(m.VersionNumber), "", " " & m.VersionNumber)).ToList()
            Return BaseLoader & " + " & String.Join(" + ", Names)
        End Function
    End Class

    ''' <summary>
    ''' 异端模组自动换端结果报告。
    ''' </summary>
    Public Class FusionConvertReport
        Public BaseLoader As String = Nothing
        Public McVersion As String = Nothing
        Public TotalScanned As Integer = 0
        Public AlreadyCompatible As Integer = 0
        Public Converted As Integer = 0
        Public DependenciesAdded As Integer = 0
        Public Skipped As Integer = 0
        Public NotFound As Integer = 0
        Public Details As New List(Of String)

        Public Function ShortSummary() As String
            Return $"扫描 {TotalScanned} 个：已兼容 {AlreadyCompatible}，已换端 {Converted}（补依赖 {DependenciesAdded}），未找到跨端版 {NotFound}，跳过 {Skipped}"
        End Function
    End Class

    Public Const ConnectorProjectId As String = "u58R1TMW"
    Public Const ForgifiedFabricApiProjectId As String = "Aqlf1Shp"
    Public Const ConnectorExtrasProjectId As String = "FYpiwiBR"
    Public Const LaunchpadProjectId As String = "voWgQoWV"
    Public Const KiltProjectId As String = "t87XZEqv"
    Public Const FabricApiProjectId As String = "P7dR8mSH"
    Public Const FabricKotlinProjectId As String = "Ha28R6CL"

    Private ReadOnly CacheLock As New Object
    Private ReadOnly ProjectVersionsCache As New Dictionary(Of String, JArray)(StringComparer.OrdinalIgnoreCase)

    ''' <summary>
    ''' 判断是否为高版本（1.20.1 及以上正式版，包括 1.21.x 和 26.x+）。低版本返回 False。
    ''' </summary>
    Public Function IsModernMcVersion(McVersion As String) As Boolean
        If String.IsNullOrWhiteSpace(McVersion) Then Return False
        Dim Clean As String = McVersion.Trim()
        Dim Parts = Clean.Split("."c)
        Dim Major As Integer = 0
        If Parts.Length = 0 OrElse Not Integer.TryParse(Parts(0), Major) Then Return False
        If Major >= 26 Then Return True
        If Major > 1 Then Return True
        If Major = 1 AndAlso Parts.Length >= 2 Then
            Dim Minor As Integer = 0
            If Not Integer.TryParse(Parts(1), Minor) Then Return False
            If Minor >= 21 Then Return True
            If Minor = 20 Then
                If Parts.Length >= 3 Then
                    Dim Patch As Integer = 0
                    If Integer.TryParse(Parts(2).Split("-"c)(0), Patch) Then Return Patch >= 1
                End If
                Return False
            End If
        End If
        Return False
    End Function

    ''' <summary>
    ''' 拉取并缓存指定 Modrinth 项目的全部版本列表。
    ''' </summary>
    Private Function FetchProjectVersions(ProjectIdOrSlug As String) As JArray
        SyncLock CacheLock
            Dim Cached As JArray = Nothing
            If ProjectVersionsCache.TryGetValue(ProjectIdOrSlug, Cached) Then Return Cached
        End SyncLock
        Dim Url As String = $"https://api.modrinth.com/v2/project/{Uri.EscapeDataString(ProjectIdOrSlug)}/version"
        Dim Token As JToken = DlModRequest(Url)
        Dim Arr = TryCast(Token, JArray)
        If Arr Is Nothing Then Throw New Exception($"Modrinth 返回格式异常（{ProjectIdOrSlug}）")
        SyncLock CacheLock
            ProjectVersionsCache(ProjectIdOrSlug) = Arr
        End SyncLock
        Return Arr
    End Function

    ''' <summary>
    ''' 从版本列表中挑出匹配 Minecraft 版本和（可选）加载器的最新可用版本。
    ''' </summary>
    Private Function PickBestVersion(Versions As JArray, McVersion As String, Optional PreferredLoader As String = Nothing, Optional RequireExactLoader As Boolean = False) As JObject
        If Versions Is Nothing Then Return Nothing
        Dim ExactLoader As JObject = Nothing
        Dim AnyLoader As JObject = Nothing
        For Each Tok In Versions
            Dim Ver = TryCast(Tok, JObject)
            If Ver Is Nothing Then Continue For
            Dim GameVers = TryCast(Ver("game_versions"), JArray)
            If GameVers Is Nothing OrElse Not GameVers.Any(Function(g) String.Equals(g.ToString(), McVersion, StringComparison.OrdinalIgnoreCase)) Then
                Continue For
            End If
            Dim Files = TryCast(Ver("files"), JArray)
            If Files Is Nothing OrElse Files.Count = 0 Then Continue For
            If AnyLoader Is Nothing Then AnyLoader = Ver
            If Not String.IsNullOrEmpty(PreferredLoader) Then
                Dim Loaders = TryCast(Ver("loaders"), JArray)
                If Loaders IsNot Nothing AndAlso Loaders.Any(Function(l) String.Equals(l.ToString(), PreferredLoader, StringComparison.OrdinalIgnoreCase)) Then
                    ExactLoader = Ver
                    Exit For
                End If
            Else
                ExactLoader = Ver
                Exit For
            End If
        Next
        If RequireExactLoader Then Return ExactLoader
        Return If(ExactLoader, AnyLoader)
    End Function

    ''' <summary>
    ''' 将 Modrinth 版本对象转化为 FusionModItem。
    ''' </summary>
    Private Function ToModItem(Ver As JObject, ProjectSlug As String, DisplayName As String, Optional IsOptional As Boolean = False) As FusionModItem
        Dim Files = TryCast(Ver("files"), JArray)
        If Files Is Nothing OrElse Files.Count = 0 Then Return Nothing
        Dim PrimaryFile As JObject = Nothing
        For Each F In Files
            Dim Obj = TryCast(F, JObject)
            If Obj IsNot Nothing AndAlso Obj("primary")?.Value(Of Boolean)() Then
                PrimaryFile = Obj
                Exit For
            End If
        Next
        If PrimaryFile Is Nothing Then PrimaryFile = TryCast(Files(0), JObject)
        If PrimaryFile Is Nothing Then Return Nothing
        Dim Url = PrimaryFile("url")?.ToString()
        Dim FileName = PrimaryFile("filename")?.ToString()
        If String.IsNullOrEmpty(Url) OrElse String.IsNullOrEmpty(FileName) Then Return Nothing
        Dim Sha1 = PrimaryFile("hashes")?("sha1")?.ToString()
        Dim SizeVal As Long = 0
        If PrimaryFile("size") IsNot Nothing Then Long.TryParse(PrimaryFile("size").ToString(), SizeVal)
        Return New FusionModItem With {
            .ProjectId = Ver("project_id")?.ToString(),
            .ProjectSlug = ProjectSlug,
            .DisplayName = DisplayName,
            .VersionNumber = Ver("version_number")?.ToString(),
            .FileName = FileName,
            .DownloadUrl = Url,
            .Sha1 = Sha1,
            .Size = SizeVal,
            .IsOptional = IsOptional
        }
    End Function

    Private Function FriendlyProjectName(ProjectId As String) As String
        If String.Equals(ProjectId, ForgifiedFabricApiProjectId, StringComparison.OrdinalIgnoreCase) Then Return "Forgified Fabric API"
        If String.Equals(ProjectId, FabricApiProjectId, StringComparison.OrdinalIgnoreCase) Then Return "Fabric API"
        If String.Equals(ProjectId, FabricKotlinProjectId, StringComparison.OrdinalIgnoreCase) Then Return "Fabric Language Kotlin"
        If String.Equals(ProjectId, LaunchpadProjectId, StringComparison.OrdinalIgnoreCase) Then Return "Launchpad"
        If String.Equals(ProjectId, ConnectorProjectId, StringComparison.OrdinalIgnoreCase) Then Return "Sinytra Connector"
        If String.Equals(ProjectId, ConnectorExtrasProjectId, StringComparison.OrdinalIgnoreCase) Then Return "Connector Extras"
        If String.Equals(ProjectId, KiltProjectId, StringComparison.OrdinalIgnoreCase) Then Return "Kilt"
        Return ProjectId
    End Function

    ''' <summary>
    ''' 解析单个版本的必选依赖（1 层深度，避免重复）。
    ''' </summary>
    Private Sub AppendRequiredDependencies(RootVer As JObject, McVersion As String, PreferredLoader As String,
                                           Target As List(Of FusionModItem), SeenIds As HashSet(Of String))
        Dim Deps = TryCast(RootVer("dependencies"), JArray)
        If Deps Is Nothing Then Return
        For Each Tok In Deps
            Dim Dep = TryCast(Tok, JObject)
            If Dep Is Nothing Then Continue For
            If Not String.Equals(Dep("dependency_type")?.ToString(), "required", StringComparison.OrdinalIgnoreCase) Then Continue For
            Dim DepProjId = Dep("project_id")?.ToString()
            If String.IsNullOrEmpty(DepProjId) OrElse SeenIds.Contains(DepProjId) Then Continue For
            Try
                Dim DepVers = FetchProjectVersions(DepProjId)
                Dim DepVer = PickBestVersion(DepVers, McVersion, PreferredLoader)
                If DepVer Is Nothing Then Continue For
                Dim Item = ToModItem(DepVer, DepProjId, FriendlyProjectName(DepProjId))
                If Item IsNot Nothing Then
                    Target.Add(Item)
                    SeenIds.Add(DepProjId)
                End If
            Catch ex As Exception
                Logger.Warn(ex, $"解析融合依赖失败：{DepProjId}（{McVersion}）")
            End Try
        Next
    End Sub

    ''' <summary>
    ''' 解析指定 MC 版本的 Sinytra Connector 融合方案（1.20.1 为 Forge 底座，1.21+ 为 NeoForge 底座）。
    ''' </summary>
    Public Function FetchConnectorBundle(McVersion As String) As FusionBundle
        Dim Bundle As New FusionBundle With {.Mode = FusionLoaderMode.Connector}
        Try
            Dim ConnectorVers = FetchProjectVersions(ConnectorProjectId)
            Dim Selected = PickBestVersion(ConnectorVers, McVersion)
            If Selected Is Nothing Then
                Bundle.Supported = False
                Bundle.Note = $"MC {McVersion} 暂未发布 Sinytra Connector（目前原生支持 1.20.1 / 1.21 / 1.21.1 / 26.1.2 / 26.2 等）；可改用「全版本智能融合」。"
                Return Bundle
            End If
            Dim Loaders = TryCast(Selected("loaders"), JArray)
            Dim IsForge As Boolean = Loaders IsNot Nothing AndAlso Loaders.Any(Function(l) String.Equals(l.ToString(), "forge", StringComparison.OrdinalIgnoreCase))
            Dim IsNeoForge As Boolean = Loaders IsNot Nothing AndAlso Loaders.Any(Function(l) String.Equals(l.ToString(), "neoforge", StringComparison.OrdinalIgnoreCase))
            Dim LoaderSlug As String = If(IsNeoForge AndAlso Not IsForge, "neoforge", If(IsForge, "forge", "neoforge"))
            Bundle.BaseLoader = If(LoaderSlug = "forge", "Forge", "NeoForge")

            Dim SeenIds As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            Dim MainItem = ToModItem(Selected, "connector", "Sinytra Connector")
            If MainItem Is Nothing Then
                Bundle.Supported = False
                Bundle.ErrorMessage = "Sinytra Connector 文件信息缺失"
                Return Bundle
            End If
            Bundle.Mods.Add(MainItem)
            SeenIds.Add(ConnectorProjectId)

            '自动解析必选依赖（Forgified Fabric API、26.x 的 Launchpad 等）
            AppendRequiredDependencies(Selected, McVersion, LoaderSlug, Bundle.Mods, SeenIds)

            '兜底：确保 Forgified Fabric API 已纳入
            If Not SeenIds.Contains(ForgifiedFabricApiProjectId) Then
                Try
                    Dim FfapiVer = PickBestVersion(FetchProjectVersions(ForgifiedFabricApiProjectId), McVersion, LoaderSlug)
                    If FfapiVer IsNot Nothing Then
                        Dim FfapiItem = ToModItem(FfapiVer, "forgified-fabric-api", "Forgified Fabric API")
                        If FfapiItem IsNot Nothing Then
                            Bundle.Mods.Add(FfapiItem)
                            SeenIds.Add(ForgifiedFabricApiProjectId)
                        End If
                    End If
                Catch ex As Exception
                    Logger.Warn(ex, $"兜底获取 Forgified Fabric API 失败（{McVersion}）")
                End Try
            End If

            '可选增强：Connector Extras（失败不阻塞）
            If Not SeenIds.Contains(ConnectorExtrasProjectId) Then
                Try
                    Dim ExtrasVer = PickBestVersion(FetchProjectVersions(ConnectorExtrasProjectId), McVersion, LoaderSlug)
                    If ExtrasVer IsNot Nothing Then
                        Dim ExtrasItem = ToModItem(ExtrasVer, "connector-extras", "Connector Extras", IsOptional:=True)
                        If ExtrasItem IsNot Nothing Then
                            Bundle.Mods.Add(ExtrasItem)
                            SeenIds.Add(ConnectorExtrasProjectId)
                        End If
                    End If
                Catch ex As Exception
                    Logger.Warn(ex, $"获取可选 Connector Extras 失败（{McVersion}）")
                End Try
            End If

            Bundle.Supported = True
            If String.Equals(Bundle.BaseLoader, "Forge", StringComparison.OrdinalIgnoreCase) Then
                Bundle.Note = "1.20.1 融合模式：Forge 底座 + Sinytra Connector，可同时加载 Forge、Fabric 与早期兼容 Forge 的 NeoForge 模组，并启用自动换端。"
            Else
                Bundle.Note = "1.21+/26.x 融合模式：NeoForge 底座 + Sinytra Connector，可同时加载 NeoForge 与 Fabric 模组，并启用启动前异端模组自动换端。"
            End If
            Return Bundle
        Catch ex As Exception
            Logger.Warn(ex, $"获取 Sinytra Connector 融合信息失败（{McVersion}）")
            Bundle.Supported = False
            Bundle.ErrorMessage = "获取 Connector 失败：" & ex.Message
            Return Bundle
        End Try
    End Function

    ''' <summary>
    ''' 解析指定 MC 版本的 Kilt 反向融合方案（Fabric 底座 + Forge/NeoForge 模组）。
    ''' </summary>
    Public Function FetchKiltBundle(McVersion As String) As FusionBundle
        Dim Bundle As New FusionBundle With {.Mode = FusionLoaderMode.Kilt}
        Try
            Dim KiltVers = FetchProjectVersions(KiltProjectId)
            Dim Selected = PickBestVersion(KiltVers, McVersion, "fabric")
            If Selected Is Nothing Then
                Bundle.Supported = False
                Bundle.Note = $"MC {McVersion} 暂未发布 Kilt（目前原生支持 1.20.1 / 1.21.1）；可改用「全版本智能融合」。"
                Return Bundle
            End If
            Bundle.BaseLoader = "Fabric"
            Dim SeenIds As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
            Dim MainItem = ToModItem(Selected, "kilt", "Kilt")
            If MainItem Is Nothing Then
                Bundle.Supported = False
                Bundle.ErrorMessage = "Kilt 文件信息缺失"
                Return Bundle
            End If
            Bundle.Mods.Add(MainItem)
            SeenIds.Add(KiltProjectId)

            AppendRequiredDependencies(Selected, McVersion, "fabric", Bundle.Mods, SeenIds)

            Bundle.Supported = True
            Bundle.Note = "Kilt 反向融合：Fabric 底座加载部分 Forge / NeoForge 模组（自动包含 Fabric API 与 Fabric Language Kotlin；实验性方案）。"
            Return Bundle
        Catch ex As Exception
            Logger.Warn(ex, $"获取 Kilt 融合信息失败（{McVersion}）")
            Bundle.Supported = False
            Bundle.ErrorMessage = "获取 Kilt 失败：" & ex.Message
            Return Bundle
        End Try
    End Function

    ''' <summary>
    ''' 构建「全高版本智能融合」方案（覆盖 1.20.1 ~ 26.4.1+ 全部高版本，跳过低版本）。
    ''' 优先复用 Sinytra Connector；若仅有 FFAPI / Launchpad（如 26.1 / 26.1.1）则自动附上；
    ''' 其余全部高版本启用启动前/一键异端模组自动换端器（扫描 mods/ → SHA-1 反查 → 自动替换为底座原生版）。
    ''' </summary>
    Public Function BuildSmartBundle(McVersion As String, ConnectorBundle As FusionBundle, HasNeoForge As Boolean, HasForge As Boolean, HasFabric As Boolean) As FusionBundle
        Dim Bundle As New FusionBundle With {.Mode = FusionLoaderMode.Smart}
        If Not IsModernMcVersion(McVersion) Then
            Bundle.Supported = False
            Bundle.Note = $"MC {McVersion} 属于低版本（< 1.20.1），按设置不启用全高版本智能融合。"
            Return Bundle
        End If

        '若该版本原生有 Connector，直接升级为 Connector + 启动前自动换端
        If ConnectorBundle IsNot Nothing AndAlso ConnectorBundle.Supported Then
            Bundle.Supported = True
            Bundle.BaseLoader = ConnectorBundle.BaseLoader
            Bundle.Mods = New List(Of FusionModItem)(ConnectorBundle.Mods)
            Bundle.Note = $"全高版本智能融合（L1 原生融合）：{ConnectorBundle.BaseLoader} + Sinytra Connector 完整兼容层 + 启动前异端模组自动换端。"
            Return Bundle
        End If

        '确定最优底座（NeoForge > Forge > Fabric）
        If HasNeoForge Then
            Bundle.BaseLoader = "NeoForge"
        ElseIf HasForge Then
            Bundle.BaseLoader = "Forge"
        ElseIf HasFabric Then
            Bundle.BaseLoader = "Fabric"
        Else
            Bundle.BaseLoader = If(McVersion.StartsWith("26.") OrElse McVersion.StartsWith("1.21") OrElse (McVersion.StartsWith("1.20.") AndAlso McVersion <> "1.20.1"), "NeoForge", "Forge")
        End If

        Dim LoaderSlug As String = Bundle.BaseLoader.ToLowerInvariant()
        Dim SeenIds As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)

        'L2：若该版本有官方 Forgified Fabric API / Launchpad（如 26.1 / 26.1.1），自动附上基础桥接层
        If LoaderSlug = "neoforge" OrElse LoaderSlug = "forge" Then
            Try
                Dim FfapiVer = PickBestVersion(FetchProjectVersions(ForgifiedFabricApiProjectId), McVersion, LoaderSlug, RequireExactLoader:=True)
                If FfapiVer IsNot Nothing Then
                    Dim Item = ToModItem(FfapiVer, "forgified-fabric-api", "Forgified Fabric API", IsOptional:=True)
                    If Item IsNot Nothing Then
                        Bundle.Mods.Add(Item)
                        SeenIds.Add(ForgifiedFabricApiProjectId)
                    End If
                End If
            Catch ex As Exception
                Logger.Warn(ex, $"探测 {McVersion} Forgified Fabric API 失败（忽略）")
            End Try
            Try
                Dim LpVer = PickBestVersion(FetchProjectVersions(LaunchpadProjectId), McVersion, LoaderSlug, RequireExactLoader:=True)
                If LpVer IsNot Nothing AndAlso Not SeenIds.Contains(LaunchpadProjectId) Then
                    Dim Item = ToModItem(LpVer, "launchpad", "Launchpad", IsOptional:=True)
                    If Item IsNot Nothing Then
                        Bundle.Mods.Add(Item)
                        SeenIds.Add(LaunchpadProjectId)
                    End If
                End If
            Catch ex As Exception
                Logger.Warn(ex, $"探测 {McVersion} Launchpad 失败（忽略）")
            End Try
        End If

        Bundle.Supported = True
        If Bundle.Mods.Any Then
            Bundle.Note = $"全高版本智能融合（L2 基础桥接 + 自动换端）：MC {McVersion} 使用 {Bundle.BaseLoader} 底座并自动配齐桥接组件，启动前自动把混入的异端模组替换为 {Bundle.BaseLoader} 原生版（原文件备份到 mods\.fusion_backup\）。"
        Else
            Bundle.Note = $"全高版本智能融合（L3 自动换端）：MC {McVersion} 暂无官方字节码兼容层，将使用 {Bundle.BaseLoader} 底座并在启动前/百宝箱中自动扫描 mods\，通过 Modrinth SHA-1 反查把异端模组一键替换为 {Bundle.BaseLoader} 原生版（原文件备份到 mods\.fusion_backup\，不崩溃、不丢文件）。"
        End If
        Return Bundle
    End Function

    ''' <summary>
    ''' 生成实例标记 JSON（写入版本目录 pcl_fusion.json）。
    ''' </summary>
    Public Function BuildFusionMarker(Mode As FusionLoaderMode, McVersion As String, BaseLoader As String) As JObject
        If Mode = FusionLoaderMode.None Then Return Nothing
        Return New JObject From {
            {"mode", Mode.ToString().ToLowerInvariant()},
            {"mcVersion", If(McVersion, "")},
            {"baseLoader", If(BaseLoader, "")},
            {"autoConvert", True},
            {"updatedAt", DateTime.UtcNow.ToString("o")}
        }
    End Function

    ''' <summary>
    ''' 写入实例融合标记文件。
    ''' </summary>
    Public Sub WriteFusionMarker(VersionFolder As String, Marker As JObject)
        If Marker Is Nothing OrElse String.IsNullOrWhiteSpace(VersionFolder) Then Return
        Try
            Dim Target = Path.Combine(VersionFolder, FusionMarkerFileName)
            FileUtils.Write(Target, Marker.ToString(Formatting.Indented))
            Logger.Info($"已写入融合标记：{Target}")
        Catch ex As Exception
            Logger.Warn(ex, "写入 pcl_fusion.json 失败")
        End Try
    End Sub

    ''' <summary>
    ''' 读取实例融合标记文件；未启用返回 Nothing。
    ''' </summary>
    Public Function ReadFusionMarker(VersionFolder As String) As JObject
        If String.IsNullOrWhiteSpace(VersionFolder) Then Return Nothing
        Try
            Dim Target = Path.Combine(VersionFolder, FusionMarkerFileName)
            If Not FileUtils.Exists(Target) Then Return Nothing
            Dim Text = FileUtils.TryReadAsString(Target)
            If String.IsNullOrWhiteSpace(Text) Then Return Nothing
            Return JObject.Parse(Text)
        Catch ex As Exception
            Logger.Warn(ex, "读取 pcl_fusion.json 失败")
            Return Nothing
        End Try
    End Function

    ''' <summary>
    ''' 读取模组 jar 的元数据清单，识别其声明支持的加载器集合（neoforge / forge / fabric / quilt）。
    ''' </summary>
    Public Function DetectJarLoaders(JarPath As String) As HashSet(Of String)
        Dim Found As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        Try
            Using Zip = ZipFile.OpenRead(JarPath)
                If Zip.GetEntry("META-INF/neoforge.mods.toml") IsNot Nothing Then Found.Add("neoforge")
                If Zip.GetEntry("META-INF/mods.toml") IsNot Nothing Then Found.Add("forge")
                If Zip.GetEntry("fabric.mod.json") IsNot Nothing Then Found.Add("fabric")
                If Zip.GetEntry("quilt.mod.json") IsNot Nothing Then Found.Add("quilt")
            End Using
        Catch ex As Exception
            Logger.Warn(ex, $"读取模组清单失败：{Path.GetFileName(JarPath)}")
        End Try
        Return Found
    End Function

    Private Function IsBridgeJarName(FileName As String) As Boolean
        Dim Low = FileName.ToLowerInvariant()
        Return Low.StartsWith("connector-") OrElse
               Low.StartsWith("connectorextras-") OrElse
               Low.StartsWith("forgified-fabric-api") OrElse
               Low.StartsWith("launchpad-") OrElse
               Low.StartsWith("kilt-") OrElse
               Low.StartsWith("optifine") OrElse
               Low.StartsWith("optifabric")
    End Function

    ''' <summary>
    ''' 批量通过 Modrinth SHA-1 反查模组对应的版本信息。
    ''' </summary>
    Private Function LookupModrinthByHashes(Hashes As List(Of String)) As JObject
        If Hashes Is Nothing OrElse Hashes.Count = 0 Then Return New JObject()
        Dim Body As New JObject From {
            {"hashes", New JArray(Hashes)},
            {"algorithm", "sha1"}
        }
        Dim Token = DlModRequest("https://api.modrinth.com/v2/version_files", HttpMethod.Post, Body.ToString(Formatting.None), "application/json")
        Return If(TryCast(Token, JObject), New JObject())
    End Function

    Private Sub DownloadModItemToFile(Item As FusionModItem, DestPath As String)
        Dim TempPath = DestPath & ".fusion_tmp"
        Dim Urls As New List(Of String) From {Item.DownloadUrl}
        Dim Mirror = DlSourceModGet(Item.DownloadUrl)
        If Mirror <> Item.DownloadUrl Then
            If Settings.Get(Of Integer)("ToolDownloadMod") = 0 Then
                Urls.Insert(0, Mirror)
            Else
                Urls.Add(Mirror)
            End If
        End If
        Dim LastEx As Exception = Nothing
        For Each U In Urls
            Try
                Using Client As New HttpClient() With {.Timeout = TimeSpan.FromSeconds(45)}
                    Client.DefaultRequestHeaders.UserAgent.ParseAdd("PCL-Fork/2.99.1.1-fork.21")
                    Dim Bytes = Client.GetByteArrayAsync(U).GetAwaiter().GetResult()
                    If Bytes Is Nothing OrElse Bytes.Length = 0 Then Throw New Exception("下载内容为空")
                    File.WriteAllBytes(TempPath, Bytes)
                End Using
                If Not String.IsNullOrEmpty(Item.Sha1) Then
                    Dim Actual = CryptographyUtils.ComputeFileHash(TempPath, CryptographyUtils.HashMethod.Sha1)
                    If Not String.Equals(Actual, Item.Sha1, StringComparison.OrdinalIgnoreCase) Then
                        Throw New Exception($"SHA-1 校验不一致：{Actual} != {Item.Sha1}")
                    End If
                End If
                If File.Exists(DestPath) Then File.Delete(DestPath)
                File.Move(TempPath, DestPath)
                Return
            Catch ex As Exception
                LastEx = ex
                Try
                    If File.Exists(TempPath) Then File.Delete(TempPath)
                Catch
                End Try
            End Try
        Next
        Throw New Exception($"下载 {Item.FileName} 失败：{LastEx?.Message}", LastEx)
    End Sub

    ''' <summary>
    ''' 扫描指定实例的 mods\，把与当前底座不匹配的异端模组自动替换为同 MC 版本底座原生版（原文件备份到 mods\.fusion_backup\）。
    ''' </summary>
    Public Function AutoConvertInstanceMods(Instance As McInstance, Optional OnLog As Action(Of String) = Nothing) As FusionConvertReport
        Dim Report As New FusionConvertReport()
        If Instance Is Nothing Then
            Report.Details.Add("未选中任何游戏版本")
            Return Report
        End If
        Dim McVer = Instance.Version.VanillaName
        Report.McVersion = McVer
        If Not IsModernMcVersion(McVer) Then
            Report.Details.Add($"MC {McVer} 为低版本（< 1.20.1），已跳过。")
            Return Report
        End If

        Dim BaseSlug As String = Nothing
        If Instance.Version.ModLoaders.HasFlagF(ModLoaders.NeoForge) Then
            BaseSlug = "neoforge"
            Report.BaseLoader = "NeoForge"
        ElseIf Instance.Version.ModLoaders.HasFlagF(ModLoaders.Forge) Then
            BaseSlug = "forge"
            Report.BaseLoader = "Forge"
        ElseIf Instance.Version.ModLoaders.HasFlagF(ModLoaders.Fabric) Then
            BaseSlug = "fabric"
            Report.BaseLoader = "Fabric"
        Else
            Report.Details.Add("当前版本未安装 NeoForge / Forge / Fabric 模组加载器。")
            Return Report
        End If

        Dim ModsDir = Path.Combine(Instance.PathIndie, "mods")
        If Not Directory.Exists(ModsDir) Then
            Report.Details.Add("mods 目录不存在，无需转换。")
            Return Report
        End If

        Dim Marker = ReadFusionMarker(Instance.PathVersion)
        Dim ModeName = Marker?("mode")?.ToString()
        Dim AllowFabricBridge As Boolean = (String.Equals(ModeName, "connector", StringComparison.OrdinalIgnoreCase))

        Dim BackupDir = Path.Combine(ModsDir, ".fusion_backup")
        Dim Jars = Directory.GetFiles(ModsDir, "*.jar", SearchOption.TopDirectoryOnly)
        Dim Candidates As New List(Of (Path As String, Name As String, Sha1 As String))
        Dim ExistingFiles As New HashSet(Of String)(Jars.Select(Function(p) Path.GetFileName(p)), StringComparer.OrdinalIgnoreCase)

        For Each JarPath In Jars
            Dim FName = Path.GetFileName(JarPath)
            Report.TotalScanned += 1
            If IsBridgeJarName(FName) Then
                Report.AlreadyCompatible += 1
                Continue For
            End If
            Dim Loaders = DetectJarLoaders(JarPath)
            If Loaders.Count = 0 Then
                Report.Skipped += 1
                Continue For
            End If
            '已包含目标底座 → 原生兼容
            If Loaders.Contains(BaseSlug) Then
                Report.AlreadyCompatible += 1
                Continue For
            End If
            '若当前为 Connector 融合实例，Fabric 模组由 Connector 原生加载，无需转换
            If AllowFabricBridge AndAlso (Loaders.Contains("fabric") OrElse Loaders.Contains("quilt")) Then
                Report.AlreadyCompatible += 1
                Continue For
            End If
            Dim Sha1 = CryptographyUtils.ComputeFileHash(JarPath, CryptographyUtils.HashMethod.Sha1).ToLowerInvariant()
            Candidates.Add((JarPath, FName, Sha1))
        Next

        If Candidates.Count = 0 Then
            Report.Details.Add($"未发现需要换端的异端模组（{Report.BaseLoader} {McVer}）。")
            Return Report
        End If

        OnLog?.Invoke($"发现 {Candidates.Count} 个非 {Report.BaseLoader} 模组，正在通过 Modrinth SHA-1 批量反查……")
        Dim HashMap As JObject
        Try
            HashMap = LookupModrinthByHashes(Candidates.Select(Function(c) c.Sha1).Distinct().ToList())
        Catch ex As Exception
            Report.Details.Add("Modrinth 批量查询失败：" & ex.Message)
            Return Report
        End Try

        Dim SeenDepIds As New HashSet(Of String)(StringComparer.OrdinalIgnoreCase)
        For Each Cand In Candidates
            Dim Hit = TryCast(HashMap(Cand.Sha1), JObject)
            If Hit Is Nothing Then
                Report.NotFound += 1
                Report.Details.Add($"未收录：{Cand.Name}（已保留原文件）")
                Continue For
            End If
            Dim ProjId = Hit("project_id")?.ToString()
            If String.IsNullOrEmpty(ProjId) Then
                Report.NotFound += 1
                Report.Details.Add($"无项目 ID：{Cand.Name}")
                Continue For
            End If
            Try
                Dim Vers = FetchProjectVersions(ProjId)
                Dim NativeVer = PickBestVersion(Vers, McVer, BaseSlug, RequireExactLoader:=True)
                If NativeVer Is Nothing Then
                    Report.NotFound += 1
                    Report.Details.Add($"无 {Report.BaseLoader} {McVer} 原生版：{Cand.Name}（已保留原文件）")
                    Continue For
                End If
                Dim Item = ToModItem(NativeVer, ProjId, ProjId)
                If Item Is Nothing Then
                    Report.Skipped += 1
                    Continue For
                End If
                '备份旧文件
                Directory.CreateDirectory(BackupDir)
                Dim BackupPath = Path.Combine(BackupDir, Cand.Name)
                If File.Exists(BackupPath) Then File.Delete(BackupPath)
                File.Move(Cand.Path, BackupPath)
                '下载原生新文件
                Dim NewPath = Path.Combine(ModsDir, Item.FileName)
                OnLog?.Invoke($"正在换端：{Cand.Name} → {Item.FileName}")
                DownloadModItemToFile(Item, NewPath)
                ExistingFiles.Add(Item.FileName)
                Report.Converted += 1
                Report.Details.Add($"已换端：{Cand.Name} → {Item.FileName}")

                '补齐必选依赖
                Dim Deps As New List(Of FusionModItem)
                AppendRequiredDependencies(NativeVer, McVer, BaseSlug, Deps, SeenDepIds)
                For Each Dep In Deps
                    If ExistingFiles.Contains(Dep.FileName) Then Continue For
                    Dim DepPath = Path.Combine(ModsDir, Dep.FileName)
                    Try
                        OnLog?.Invoke($"正在补齐依赖：{Dep.FileName}")
                        DownloadModItemToFile(Dep, DepPath)
                        ExistingFiles.Add(Dep.FileName)
                        Report.DependenciesAdded += 1
                        Report.Details.Add($"已补依赖：{Dep.FileName}")
                    Catch depEx As Exception
                        Logger.Warn(depEx, $"补齐依赖失败：{Dep.FileName}")
                    End Try
                Next
            Catch ex As Exception
                Report.Skipped += 1
                Report.Details.Add($"换端失败：{Cand.Name}（{ex.Message}）")
                Logger.Warn(ex, $"自动换端失败：{Cand.Name}")
            End Try
        Next

        Return Report
    End Function

End Module
