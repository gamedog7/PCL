Public Class PageOtherAbout

    Private Shadows IsLoaded As Boolean = False
    Private Sub PageOtherAbout_Loaded(sender As Object, e As RoutedEventArgs) Handles Me.Loaded

        '重复加载部分
        PanBack.ScrollToHome()

        '非重复加载部分
        If IsLoaded Then Return
        IsLoaded = True

        ItemAboutPcl.Info = ItemAboutPcl.Info.Replace("%VERSION%", VersionDisplay).Replace("%VERSIONCODE%", VersionCode).Replace("%BRANCH%", CInt(BuildType))
        If BuildType = BuildTypes.Debug Then
            BtnDonateDonate.Visibility = Visibility.Collapsed
            BtnDonateOutput.Visibility = Visibility.Visible
        End If

    End Sub

    Public Shared Sub CopyIdentify() Handles BtnDonateCopy.Click
        ClipboardSet(Identify)
    End Sub
    Private Sub BtnDonateCodeInput_Click() Handles BtnDonateInput.Click
        InputPotatoCode(False)
    End Sub
    Private Sub BtnDonateOutput_Click(sender As Object, e As EventArgs) Handles BtnDonateOutput.Click
        GeneratePotatoCode()
    End Sub
    Private Sub BtnAboutUpdate_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnAboutUpdate.Click
        UpdateCheckByButton()
    End Sub

    'fork.18-beta：检查 fork 更新（包含预发布，取最新一条发布）
    Private Const ForkVersionTag As String = "2.99.1.1-fork.18-beta"
    Private Const ForkReleasesApi As String = "https://api.github.com/repos/gamedog7/PCL/releases?per_page=1"

    Private Sub BtnForkUpdate_Click(sender As Object, e As MouseButtonEventArgs) Handles BtnForkUpdate.Click
        If Not BtnForkUpdate.IsEnabled Then Return
        BtnForkUpdate.IsEnabled = False
        LabForkUpdate.Text = "正在检查……"
        RunInNewThread(
            Sub()
                Dim Result As String
                Dim NewUrl As String = Nothing
                Try
                    Dim Raw As String = NetRequestByClient(ForkReleasesApi, Timeout:=10000, SimulateBrowserHeaders:=True, RequireJson:=True)
                    Dim Releases As JArray = JArray.Parse(Raw)
                    If Releases.Count = 0 Then Throw New Exception("Releases 返回为空")
                    Dim Json As JObject = Releases(0)
                    Dim Tag As String = If(Json("tag_name")?.ToString, "").Trim()
                    Dim Url As String = If(Json("html_url")?.ToString, "").Trim()
                    If Tag = "" Then
                        Result = "检查更新失败：返回内容里没有版本号"
                    ElseIf Tag = ForkVersionTag Then
                        Result = "已经是最新版本（" & Tag & "）"
                    Else
                        Result = "发现新版本：" & Tag & "（当前 " & ForkVersionTag & "）"
                        If Url <> "" Then NewUrl = Url
                    End If
                Catch ex As Exception
                    Logger.Warn(ex, "检查 fork 更新失败")
                    Result = "检查更新失败，请检查网络"
                End Try
                RunInUi(
                    Sub()
                        LabForkUpdate.Text = Result
                        BtnForkUpdate.IsEnabled = True
                        If NewUrl IsNot Nothing Then
                            If MyMsgBox("发现新的 fork 版本：" & vbCrLf & Result & vbCrLf & vbCrLf & "是否打开发布页面？", "检查更新", "打开页面", "稍后") = 1 Then OpenWebsite(NewUrl)
                        End If
                    End Sub)
            End Sub, "检查 fork 更新")
    End Sub

End Class
