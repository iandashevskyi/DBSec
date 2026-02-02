using System;
using System.Windows;
using Microsoft.Data.SqlClient;
using DBSec.Data; 

namespace DBSec.Windows
{
    public partial class LoginWindow : Window
    {
        public LoginWindow() => InitializeComponent();

        private void Login_Click(object sender, RoutedEventArgs e)
        {
            DbContext.CurrentLogin = txtLogin.Text;
            DbContext.CurrentPassword = txtPass.Password;

            try 
            {
                using (var conn = DbContext.GetConnection()) 
                {
                    // 1. САМОЕ ВАЖНОЕ: Забираем ID, Имя и Паспорт
                    var cmd = new SqlCommand("SELECT Id, Fullname, Passport FROM Person WHERE SystemLogin = @l", conn);
                    cmd.Parameters.AddWithValue("@l", DbContext.CurrentLogin);

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            // ВОТ ЗДЕСЬ мы запоминаем, кто зашел
                            DbContext.CurrentUserId = reader.GetInt32(0); 
                            DbContext.CurrentUserFullName = reader.GetString(1);
                            DbContext.CurrentUserPassport = reader.GetString(2);
                        }
                        else
                        {
                            MessageBox.Show("Пользователь не найден в таблице Person!");
                            return;
                        }
                    }

                    // 2. Проверяем роль
                    var roleCmd = new SqlCommand("SELECT CASE WHEN IS_ROLEMEMBER('EmployeeRole') = 1 THEN 'Operator' ELSE 'Client' END", conn);
                    DbContext.UserRole = roleCmd.ExecuteScalar().ToString();
                    
                    // Проверка на админа
                    var adminCmd = new SqlCommand("SELECT IS_ROLEMEMBER('db_owner')", conn);
                    DbContext.IsAdmin = (int)adminCmd.ExecuteScalar() == 1;

                    // 3. Открываем окно
                    if (DbContext.UserRole == "Operator" || DbContext.IsAdmin)
                        new OperatorWindow().Show();
                    else
                        new ClientWindow().Show();

                    this.Close();
                }
            }
            catch (Exception ex) { MessageBox.Show("Ошибка входа: " + ex.Message); }
        }
    }
}