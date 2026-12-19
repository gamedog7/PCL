Public Module ModFusion

    ''' <summary>
    ''' 多加载器融合方案枚举。
    ''' </summary>
    Public Enum FusionLoaderMode
        None = 0
        ''' <summary>Sinytra Connector：1.20.1 用 Forge 底座，1.21+ 用 NeoForge 底座，自动拉取 FFAPI / Extras / Launchpad 等必选依赖。</summary>
        Connector = 1
        ''' <summary>Kilt：Fabric 底座加载 Forge/NeoForge 模组，自动拉取 Fabric API / Fabric Language Kotlin 等必选依赖。</summary>
        Kilt = 2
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
            Dim Names = Mods.Select(Function(m) m.DisplayName & If(String.IsNullOrEmpty(m.VersionNumber), "", " " & m.VersionNumber)).ToList()
            Return BaseLoader & " + " & String.Join(" + ", Names)
        End Function
    End Class

    Public Const ConnectorProjectId As String = "u58R1TMW"
    Public Const ForgifiedFabricApiProjectId As String = "Aqlf1Shp"
    Public Const ConnectorExtrasProjectId As String = "FYpiwiBR"
    Public Const KiltProjectId As String = "t87XZEqv"
    Public Const FabricApiProjectId As String = "P7dR8mSH"
    Public Const FabricKotlinProjectId As String = "Ha28R6CL"

    Private ReadOnly CacheLock As New Object
    Private ReadOnly ProjectVersionsCache As New Dictionary(Of String, JArray)(StringComparer.OrdinalIgnoreCase)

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
    Private Function PickBestVersion(Versions As JArray, McVersion As String, Optional PreferredLoader As String = Nothing) As JObject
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
                Dim FriendlyName = DepProjId
                If String.Equals(DepProjId, ForgifiedFabricApiProjectId, StringComparison.OrdinalIgnoreCase) Then
                    FriendlyName = "Forgified Fabric API"
                ElseIf String.Equals(DepProjId, FabricApiProjectId, StringComparison.OrdinalIgnoreCase) Then
                    FriendlyName = "Fabric API"
                ElseIf String.Equals(DepProjId, FabricKotlinProjectId, StringComparison.OrdinalIgnoreCase) Then
                    FriendlyName = "Fabric Language Kotlin"
                ElseIf String.Equals(DepProjId, "voWgQoWV", StringComparison.OrdinalIgnoreCase) Then
                    FriendlyName = "Launchpad"
                End If
                Dim Item = ToModItem(DepVer, DepProjId, FriendlyName)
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
                Bundle.Note = $"MC {McVersion} 暂未发布 Sinytra Connector（目前支持 1.20.1 / 1.21 / 1.21.1 / 26.1.2 / 26.2 等）"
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
                Bundle.Note = "1.20.1 融合模式：Forge 底座 + Sinytra Connector，可同时加载 Forge、Fabric 与早期兼容 Forge 的 NeoForge 模组。"
            Else
                Bundle.Note = "1.21+ 融合模式：NeoForge 底座 + Sinytra Connector，可同时加载 NeoForge 与 Fabric 模组。（1.20.2+ 的 NeoForge 与新版 Forge API 已分家，暂无稳定 Forge→NeoForge 桥接层；如需老 Forge 独享模组请选择 1.20.1 融合版）"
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
                Bundle.Note = $"MC {McVersion} 暂未发布 Kilt（目前支持 1.20.1 / 1.21.1）"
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

            '自动解析必选依赖（Fabric API、Fabric Language Kotlin）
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

End Module
