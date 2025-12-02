Public Class Form1

    ' Make Load async so we can await WebView2 initialization
    Private Async Sub Form1_Load(sender As Object, e As EventArgs) Handles MyBase.Load
        Dim htmlPath As String = System.IO.Path.Combine(Application.StartupPath, "wwwroot\index.html")

        If System.IO.File.Exists(htmlPath) Then
            ' Ensure WebView2 is ready
            Await WebView21.EnsureCoreWebView2Async(Nothing)

            ' Navigate to your local HTML file
            WebView21.Source = New Uri(htmlPath)
        Else
            MessageBox.Show("index.html not found at: " & htmlPath)
        End If
    End Sub

End Class
