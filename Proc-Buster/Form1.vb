Imports MySql.Data.MySqlClient
Imports Microsoft.Web.WebView2.Core
Imports System.Security.Cryptography
Imports System.Text

Public Class Form1

    ' ================================
    ' PASSWORD HASH FUNCTION (SHA256)
    ' ================================
    Private Function HashPassword(password As String) As String
        Using sha As SHA256 = SHA256.Create()
            Dim bytes As Byte() = Encoding.UTF8.GetBytes(password)
            Dim hash As Byte() = sha.ComputeHash(bytes)
            Return Convert.ToBase64String(hash)
        End Using
    End Function

    ' Store logged in user ID
    Private CurrentUserId As Integer = -1

    ' ================================
    ' FORM LOAD
    ' ================================
    Private Async Sub Form1_Load(sender As Object, e As EventArgs) Handles MyBase.Load

        Dim htmlPath As String = System.IO.Path.Combine(Application.StartupPath, "wwwroot\login.html")

        If System.IO.File.Exists(htmlPath) Then

            Await WebView21.EnsureCoreWebView2Async(Nothing)

            ' Attach JS message listener
            AddHandler WebView21.CoreWebView2.WebMessageReceived, AddressOf HandleWebMessage

            WebView21.Source = New Uri(htmlPath)

        Else
            MessageBox.Show("login.html not found.")
        End If

    End Sub


    ' ================================
    ' MYSQL CONNECTION
    ' ================================
    Private Function GetConnection() As MySqlConnection
        Dim connStr As String = "server=localhost;userid=root;password=root;database=procrastination_buster;"
        Return New MySqlConnection(connStr)
    End Function


    ' ================================
    ' HANDLE JS MESSAGES
    ' ================================
    Private Sub HandleWebMessage(sender As Object, e As CoreWebView2WebMessageReceivedEventArgs)

        Dim message As String = e.TryGetWebMessageAsString()

        If message.Contains("""type"":""register""") Then
            HandleRegister(message)
        ElseIf message.Contains("""type"":""login""") Then
            HandleLogin(message)
        End If

    End Sub


    ' ================================
    ' REGISTER USER
    ' ================================
    Private Sub HandleRegister(json As String)

        Dim name As String = ExtractValue(json, "name")
        Dim email As String = ExtractValue(json, "email")
        Dim password As String = ExtractValue(json, "password")

        Try
            Using conn = GetConnection()
                conn.Open()

                Dim query As String = "INSERT INTO users(full_name,email,password) VALUES(@n,@e,@p)"

                Using cmd As New MySqlCommand(query, conn)
                    cmd.Parameters.AddWithValue("@n", name)
                    cmd.Parameters.AddWithValue("@e", email)

                    ' HASH PASSWORD BEFORE SAVING
                    Dim hashedPassword As String = HashPassword(password)
                    cmd.Parameters.AddWithValue("@p", hashedPassword)

                    cmd.ExecuteNonQuery()
                End Using
            End Using

            MessageBox.Show("Registration Successful!")

        Catch ex As Exception
            MessageBox.Show("Registration Failed: " & ex.Message)
        End Try

    End Sub


    ' ================================
    ' LOGIN USER
    ' ================================
    Private Sub HandleLogin(json As String)

        Dim email As String = ExtractValue(json, "email")
        Dim enteredPassword As String = ExtractValue(json, "password")

        Try
            Using conn = GetConnection()
                conn.Open()

                Dim query As String = "SELECT id, password FROM users WHERE email=@e"

                Using cmd As New MySqlCommand(query, conn)
                    cmd.Parameters.AddWithValue("@e", email)

                    Using reader = cmd.ExecuteReader()
                        If reader.Read() Then

                            Dim storedHash As String = reader("password").ToString()

                            ' HASH ENTERED PASSWORD
                            Dim enteredHash As String = HashPassword(enteredPassword)

                            If storedHash = enteredHash Then

                                CurrentUserId = Convert.ToInt32(reader("id"))
                                MessageBox.Show("Login Successful!")

                                Dim dashboard As New Form2(CurrentUserId)
                                dashboard.Show()
                                Me.Hide()

                            Else
                                MessageBox.Show("Wrong Password")
                            End If

                        Else
                            MessageBox.Show("User Not Found")
                        End If
                    End Using
                End Using
            End Using

        Catch ex As Exception
            MessageBox.Show("Login Failed: " & ex.Message)
        End Try

    End Sub


    ' ================================
    ' SIMPLE JSON VALUE EXTRACTOR
    ' ================================
    Private Function ExtractValue(json As String, key As String) As String
        Dim pattern = """" & key & """:"""
        Dim start = json.IndexOf(pattern) + pattern.Length
        Dim [end] = json.IndexOf("""", start)
        Return json.Substring(start, [end] - start)
    End Function

End Class