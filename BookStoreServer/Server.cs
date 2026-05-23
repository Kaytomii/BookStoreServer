using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using System.Net;
using System.Text;
using System.Text.Json;

namespace BookStoreServer;

public class Server
{
    private readonly string connStr =
        "Server=.\\SQLEXPRESS;Database=BookStore;Trusted_Connection=True;";

    private readonly string host = "http://127.0.0.1:8080/";

    public async Task Start()
    {
        var server = new HttpListener();
        server.Prefixes.Add(host);
        server.Start();
        Console.WriteLine("Server started");

        while (true)
        {
            var ctx = await server.GetContextAsync();
            var req = ctx.Request;
            var res = ctx.Response;

            if (req.HttpMethod == "GET" && req.Url.AbsolutePath == "/books")
            {
                var list = GetAllBooks();
                WriteJson(res, list);
            }
            else if (req.HttpMethod == "GET" && req.Url.AbsolutePath.StartsWith("/books/"))
            {
                int id = int.Parse(req.Url.AbsolutePath.Replace("/books/", ""));
                var book = GetBookById(id);
                object result = book != null ? book : new { error = "Not found" };
                WriteJson(res, result);
            }
            else if (req.HttpMethod == "GET" && req.Url.AbsolutePath == "/filter")
            {
                string? author = req.QueryString["author"];
                string? title = req.QueryString["title"];
                var list = FilterBooks(author, title);
                WriteJson(res, list);
            }
            else if (req.HttpMethod == "POST" && req.Url.AbsolutePath == "/books")
            {
                using var reader = new StreamReader(req.InputStream);
                string body = await reader.ReadToEndAsync();
                var book = JsonSerializer.Deserialize<Book>(body);
                if (book != null)
                {
                    var added = AddBook(book);
                    WriteJson(res, added);
                }
            }
            else if (req.HttpMethod == "PUT" && req.Url.AbsolutePath.StartsWith("/books/"))
            {
                int id = int.Parse(req.Url.AbsolutePath.Replace("/books/", ""));
                using var reader = new StreamReader(req.InputStream);
                string body = await reader.ReadToEndAsync();
                var book = JsonSerializer.Deserialize<Book>(body);
                if (book != null)
                {
                    bool ok = UpdateBook(id, book);
                    WriteJson(res, new { updated = ok });
                }
            }
            else if (req.HttpMethod == "DELETE" && req.Url.AbsolutePath == "/books")
            {
                DeleteAllBooks();
                WriteJson(res, new { deleted = "all" });
            }
            else if (req.HttpMethod == "DELETE" && req.Url.AbsolutePath.StartsWith("/books/"))
            {
                int id = int.Parse(req.Url.AbsolutePath.Replace("/books/", ""));
                bool ok = DeleteBook(id);
                WriteJson(res, new { deleted = ok });
            }
            else
            {
                WriteJson(res, new { error = "Unknown endpoint" });
            }

            res.Close();
        }
    }

    private List<Book> GetAllBooks()
    {
        var list = new List<Book>();
        using var conn = new SqlConnection(connStr);
        conn.Open();
        var cmd = new SqlCommand("SELECT * FROM Books", conn);
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Book
            {
                Id = r.GetInt32(0),
                Title = r.GetString(1),
                Author = r.GetString(2),
                Year = r.GetInt32(3),
                Price = r.GetDouble(4)
            });
        }
        return list;
    }

    private Book? GetBookById(int id)
    {
        using var conn = new SqlConnection(connStr);
        conn.Open();
        var cmd = new SqlCommand("SELECT * FROM Books WHERE Id=@id", conn);
        cmd.Parameters.AddWithValue("@id", id);
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        return new Book
        {
            Id = r.GetInt32(0),
            Title = r.GetString(1),
            Author = r.GetString(2),
            Year = r.GetInt32(3),
            Price = r.GetDouble(4)
        };
    }

    private List<Book> FilterBooks(string? author, string? title)
    {
        var list = new List<Book>();
        using var conn = new SqlConnection(connStr);
        conn.Open();

        string sql = "SELECT * FROM Books WHERE 1=1";
        if (author != null) sql += " AND Author LIKE @a";
        if (title != null) sql += " AND Title LIKE @t";

        var cmd = new SqlCommand(sql, conn);
        if (author != null) cmd.Parameters.AddWithValue("@a", "%" + author + "%");
        if (title != null) cmd.Parameters.AddWithValue("@t", "%" + title + "%");

        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            list.Add(new Book
            {
                Id = r.GetInt32(0),
                Title = r.GetString(1),
                Author = r.GetString(2),
                Year = r.GetInt32(3),
                Price = r.GetDouble(4)
            });
        }
        return list;
    }

    private Book AddBook(Book b)
    {
        using var conn = new SqlConnection(connStr);
        conn.Open();
        var cmd = new SqlCommand(
            "INSERT INTO Books (Title, Author, Year, Price) OUTPUT INSERTED.Id VALUES (@t,@a,@y,@p)",
            conn);
        cmd.Parameters.AddWithValue("@t", b.Title);
        cmd.Parameters.AddWithValue("@a", b.Author);
        cmd.Parameters.AddWithValue("@y", b.Year);
        cmd.Parameters.AddWithValue("@p", b.Price);

        b.Id = (int)cmd.ExecuteScalar();
        return b;
    }

    private bool UpdateBook(int id, Book b)
    {
        using var conn = new SqlConnection(connStr);
        conn.Open();
        var cmd = new SqlCommand(
            "UPDATE Books SET Title=@t, Author=@a, Year=@y, Price=@p WHERE Id=@id",
            conn);
        cmd.Parameters.AddWithValue("@t", b.Title);
        cmd.Parameters.AddWithValue("@a", b.Author);
        cmd.Parameters.AddWithValue("@y", b.Year);
        cmd.Parameters.AddWithValue("@p", b.Price);
        cmd.Parameters.AddWithValue("@id", id);

        return cmd.ExecuteNonQuery() > 0;
    }

    private bool DeleteBook(int id)
    {
        using var conn = new SqlConnection(connStr);
        conn.Open();
        var cmd = new SqlCommand("DELETE FROM Books WHERE Id=@id", conn);
        cmd.Parameters.AddWithValue("@id", id);
        return cmd.ExecuteNonQuery() > 0;
    }

    private void DeleteAllBooks()
    {
        using var conn = new SqlConnection(connStr);
        conn.Open();
        var cmd = new SqlCommand("DELETE FROM Books", conn);
        cmd.ExecuteNonQuery();
    }

    private void WriteJson(HttpListenerResponse res, object obj)
    {
        string json = JsonSerializer.Serialize(obj);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        res.ContentType = "application/json";
        res.ContentLength64 = bytes.Length;
        res.OutputStream.Write(bytes, 0, bytes.Length);
    }
}
