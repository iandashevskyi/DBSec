using System;
using System.Data;
using Microsoft.Data.SqlClient;

namespace DBSec.Data
{
    public static class DbContext
    {
        private const string ConnString = "Server=.\\SQLEXPRESS;Database=MFO_courseproject;Integrated Security=False;TrustServerCertificate=True;";

        public static string CurrentLogin { get; set; }
        public static string CurrentPassword { get; set; }
        public static int CurrentUserId { get; set; }
        public static string UserRole { get; set; }
        public static bool IsAdmin { get; set; }

        public static string CurrentUserFullName { get; set; }
        public static string CurrentUserPassport { get; set; }

        public static SqlConnection GetConnection()
        {
            var builder = new SqlConnectionStringBuilder(ConnString)
            {
                UserID = CurrentLogin,
                Password = CurrentPassword
            };

            var conn = new SqlConnection(builder.ConnectionString);
            conn.Open();


            if (CurrentUserId > 0)
            {
                using (var cmd = new SqlCommand("EXEC sp_set_session_context @key=N'UserId', @value=@id", conn))
                {

                    cmd.Parameters.Add("@id", SqlDbType.Int).Value = CurrentUserId;
                    cmd.ExecuteNonQuery();
                }
            }
            
            return conn;
        }

        public static DataTable GetTable(string sql)
        {
            using (var conn = GetConnection())
            {
                var dt = new DataTable();
                using (var adp = new SqlDataAdapter(sql, conn)) adp.Fill(dt);
                return dt;
            }
        }
    }
}