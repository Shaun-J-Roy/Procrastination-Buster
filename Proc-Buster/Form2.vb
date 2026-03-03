Imports Microsoft.Web.WebView2.Core
Imports MySql.Data.MySqlClient
Imports System.Security.Cryptography
Imports System.IO
Imports System.Text

Public Class Form2

    Private CurrentUserId As Integer
    Private encryptionKey As String = "1234567890123456" ' 16 chars AES key

    Public Sub New(userId As Integer)
        InitializeComponent()
        CurrentUserId = userId
    End Sub

    ' ================= AES ENCRYPT =================

    Private Function Encrypt(text As String) As String
        If String.IsNullOrEmpty(text) Then Return ""

        Using aes As New AesManaged()
            aes.Key = Encoding.UTF8.GetBytes(encryptionKey)
            aes.IV = Encoding.UTF8.GetBytes(encryptionKey)

            Dim encryptor = aes.CreateEncryptor()

            Using ms As New MemoryStream()
                Using cs As New CryptoStream(ms, encryptor, CryptoStreamMode.Write)
                    Using sw As New StreamWriter(cs)
                        sw.Write(text)
                    End Using
                End Using
                Return Convert.ToBase64String(ms.ToArray())
            End Using
        End Using
    End Function

    ' ================= AES DECRYPT =================

    Private Function Decrypt(cipherText As String) As String
        If String.IsNullOrEmpty(cipherText) Then Return ""

        Try
            Using aes As New AesManaged()
                aes.Key = Encoding.UTF8.GetBytes(encryptionKey)
                aes.IV = Encoding.UTF8.GetBytes(encryptionKey)

                Dim decryptor = aes.CreateDecryptor()

                Using ms As New MemoryStream(Convert.FromBase64String(cipherText))
                    Using cs As New CryptoStream(ms, decryptor, CryptoStreamMode.Read)
                        Using sr As New StreamReader(cs)
                            Return sr.ReadToEnd()
                        End Using
                    End Using
                End Using
            End Using
        Catch
            ' If old plaintext exists, return as-is
            Return cipherText
        End Try
    End Function

    ' ================= FORM LOAD =================

    Private Async Sub Form2_Load(sender As Object, e As EventArgs) Handles MyBase.Load

        Dim htmlPath As String = IO.Path.Combine(Application.StartupPath, "wwwroot\dashboard.html")

        If IO.File.Exists(htmlPath) Then

            Await WebView21.EnsureCoreWebView2Async(Nothing)

            AddHandler WebView21.CoreWebView2.WebMessageReceived, AddressOf HandleWebMessage
            AddHandler WebView21.CoreWebView2.DOMContentLoaded, AddressOf InjectUserData

            WebView21.Source = New Uri(htmlPath)

        Else
            MessageBox.Show("dashboard.html not found.")
        End If

    End Sub

    ' ================= HANDLE JS MESSAGES =================

    Private Sub HandleWebMessage(sender As Object, e As CoreWebView2WebMessageReceivedEventArgs)

        Dim message As String = e.TryGetWebMessageAsString()

        If message.Contains("""type"":""logout""") Then
            Dim login As New Form1()
            login.Show()
            Me.Close()
        End If

        If message.Contains("""type"":""addTask""") Then AddTask(message)
        If message.Contains("""type"":""loadTasks""") Then LoadTasks()
        If message.Contains("""type"":""deleteTask""") Then DeleteTask(message)
        If message.Contains("""type"":""updateTask""") Then UpdateTask(message)
        If message.Contains("""type"":""toggleComplete""") Then ToggleComplete(message)

    End Sub

    ' ================= DATABASE CONNECTION =================

    Private Function GetConnection() As MySqlConnection
        Dim connStr As String = "server=localhost;userid=root;password=root;database=procrastination_buster;"
        Return New MySqlConnection(connStr)
    End Function

    ' ================= SAFE ID EXTRACTOR =================

    Private Function ExtractId(json As String) As Integer
        Dim idPattern As String = """id"":"
        Dim start As Integer = json.IndexOf(idPattern)
        If start = -1 Then Return -1

        start += idPattern.Length
        Dim endPos As Integer = json.IndexOf(",", start)
        If endPos = -1 Then endPos = json.IndexOf("}", start)

        Dim idString As String = json.Substring(start, endPos - start).Trim()

        Dim id As Integer
        If Integer.TryParse(idString, id) Then
            Return id
        End If

        Return -1
    End Function

    ' ================= CREATE =================

    Private Sub AddTask(json As String)

        Dim title As String = ExtractValue(json, "title")
        Dim dateValue As String = ExtractValue(json, "date")
        Dim priority As String = ExtractValue(json, "priority")
        Dim notes As String = ExtractValue(json, "notes")

        Dim encryptedNotes As String = Encrypt(notes)

        Using conn = GetConnection()
            conn.Open()

            Dim query = "INSERT INTO tasks(user_id,title,due_date,priority,notes,completed)
                         VALUES(@u,@t,@d,@p,@n,0)"

            Using cmd As New MySqlCommand(query, conn)
                cmd.Parameters.AddWithValue("@u", CurrentUserId)
                cmd.Parameters.AddWithValue("@t", title)

                If dateValue = "" Then
                    cmd.Parameters.AddWithValue("@d", DBNull.Value)
                Else
                    cmd.Parameters.AddWithValue("@d", Date.Parse(dateValue))
                End If

                cmd.Parameters.AddWithValue("@p", priority)
                cmd.Parameters.AddWithValue("@n", encryptedNotes)
                cmd.ExecuteNonQuery()
            End Using
        End Using

        LoadTasks()
    End Sub

    ' ================= READ =================

    Private Sub LoadTasks()

        Dim json As String = "["

        Using conn = GetConnection()
            conn.Open()

            Dim query = "SELECT * FROM tasks WHERE user_id=@u ORDER BY created_at DESC"

            Using cmd As New MySqlCommand(query, conn)
                cmd.Parameters.AddWithValue("@u", CurrentUserId)

                Using reader = cmd.ExecuteReader()

                    While reader.Read()

                        Dim decryptedNotes As String = ""
                        If Not IsDBNull(reader("notes")) Then
                            decryptedNotes = Decrypt(reader("notes").ToString())
                        End If

                        json &= "{"
                        json &= """id"":" & reader("id") & ","
                        json &= """title"":""" & reader("title").ToString().Replace("""", "'") & ""","
                        json &= """date"":""" & If(IsDBNull(reader("due_date")), "", CDate(reader("due_date")).ToString("yyyy-MM-dd")) & ""","
                        json &= """priority"":""" & reader("priority").ToString() & ""","
                        json &= """notes"":""" & decryptedNotes.Replace("""", "'") & ""","
                        json &= """completed"":" & If(reader("completed"), "true", "false")
                        json &= "},"

                    End While
                End Using
            End Using
        End Using

        If json.EndsWith(",") Then
            json = json.Substring(0, json.Length - 1)
        End If

        json &= "]"

        WebView21.ExecuteScriptAsync("loadTasksFromVB(" & json & ");")
    End Sub

    ' ================= UPDATE =================

    Private Sub UpdateTask(json As String)

        Dim id As Integer = ExtractId(json)
        If id = -1 Then Exit Sub

        Dim title As String = ExtractValue(json, "title")
        Dim dateValue As String = ExtractValue(json, "date")
        Dim priority As String = ExtractValue(json, "priority")
        Dim notes As String = ExtractValue(json, "notes")

        Dim encryptedNotes As String = Encrypt(notes)

        Using conn = GetConnection()
            conn.Open()

            Dim query = "UPDATE tasks SET title=@t,due_date=@d,priority=@p,notes=@n
                         WHERE id=@id AND user_id=@u"

            Using cmd As New MySqlCommand(query, conn)
                cmd.Parameters.AddWithValue("@id", id)
                cmd.Parameters.AddWithValue("@u", CurrentUserId)
                cmd.Parameters.AddWithValue("@t", title)

                If dateValue = "" Then
                    cmd.Parameters.AddWithValue("@d", DBNull.Value)
                Else
                    cmd.Parameters.AddWithValue("@d", Date.Parse(dateValue))
                End If

                cmd.Parameters.AddWithValue("@p", priority)
                cmd.Parameters.AddWithValue("@n", encryptedNotes)
                cmd.ExecuteNonQuery()
            End Using
        End Using

        LoadTasks()
    End Sub

    ' ================= DELETE =================

    Private Sub DeleteTask(json As String)

        Dim id As Integer = ExtractId(json)
        If id = -1 Then Exit Sub

        Using conn = GetConnection()
            conn.Open()

            Dim query = "DELETE FROM tasks WHERE id=@id AND user_id=@u"

            Using cmd As New MySqlCommand(query, conn)
                cmd.Parameters.AddWithValue("@id", id)
                cmd.Parameters.AddWithValue("@u", CurrentUserId)
                cmd.ExecuteNonQuery()
            End Using
        End Using

        LoadTasks()
    End Sub

    ' ================= TOGGLE COMPLETE =================

    Private Sub ToggleComplete(json As String)

        Dim id As Integer = ExtractId(json)
        If id = -1 Then Exit Sub

        Using conn = GetConnection()
            conn.Open()

            Dim query = "UPDATE tasks SET completed = NOT completed WHERE id=@id AND user_id=@u"

            Using cmd As New MySqlCommand(query, conn)
                cmd.Parameters.AddWithValue("@id", id)
                cmd.Parameters.AddWithValue("@u", CurrentUserId)
                cmd.ExecuteNonQuery()
            End Using
        End Using

        LoadTasks()
    End Sub

    ' ================= USER INJECTION =================

    Private Sub InjectUserData(sender As Object, e As CoreWebView2DOMContentLoadedEventArgs)

        Using conn = GetConnection()
            conn.Open()

            Dim query = "SELECT full_name,email FROM users WHERE id=@id"

            Using cmd As New MySqlCommand(query, conn)
                cmd.Parameters.AddWithValue("@id", CurrentUserId)

                Using reader = cmd.ExecuteReader()
                    If reader.Read() Then
                        Dim name = reader("full_name").ToString()
                        Dim email = reader("email").ToString()
                        Dim initial = name.Substring(0, 1).ToUpper()

                        Dim script =
                            $"document.getElementById('drawerName').innerText='{name}';
                              document.getElementById('drawerEmail').innerText='{email}';
                              document.querySelectorAll('.profile-avatar').forEach(el=>el.innerText='{initial}');"

                        WebView21.ExecuteScriptAsync(script)
                    End If
                End Using
            End Using
        End Using

        LoadTasks()
    End Sub

    ' ================= SIMPLE STRING EXTRACTOR =================

    Private Function ExtractValue(json As String, key As String) As String
        Dim pattern = """" & key & """:"""
        Dim start = json.IndexOf(pattern)
        If start = -1 Then Return ""
        start += pattern.Length
        Dim [end] = json.IndexOf("""", start)
        Return json.Substring(start, [end] - start)
    End Function

End Class