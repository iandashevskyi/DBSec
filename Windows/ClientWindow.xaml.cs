using System;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using DBSec.Data;
using Microsoft.Data.SqlClient;

namespace DBSec.Windows
{
    public partial class ClientWindow : Window
    {
        private int selectedLoanId = -1;

        public ClientWindow()
        {
            InitializeComponent();
            LoadLoans();

            txtUserDisplayName.Text = DbContext.CurrentUserFullName;
            txtUserPassportDisplay.Text = DbContext.CurrentUserPassport;
            txtUserRoleDisplay.Text = DbContext.UserRole.ToUpper();
            txtUserRoleDisplay.Text = DbContext.UserRole == "Client" ? "КЛИЕНТ" : "-";
        }

        private void LoadLoans()
        {
            try {
                dgLoans.ItemsSource = DbContext.GetTable("SELECT * FROM v_ClientCurrentDebt").DefaultView;
            } catch (Exception ex) { MessageBox.Show("Ошибка загрузки займов: " + ex.Message); }
        }

        //событие выбор займа в таблице
        private void dgLoans_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgLoans.SelectedItem is DataRowView row)
            {
                selectedLoanId = Convert.ToInt32(row["loanAgreementId"]);
                lblSelectedLoan.Text = $"Выбран займ №{selectedLoanId}";
                lblSelectedLoan.Foreground = System.Windows.Media.Brushes.Black;
                panelPayment.IsEnabled = true;

                LoadPayments();
            }
        }

        //загрузка истории платежей
        private void LoadPayments()
        {
            if (selectedLoanId == -1) return;
            try {
                string sql = $"SELECT paymentId, paymentDate, paymentAmount FROM Payment WHERE loanId = {selectedLoanId} ORDER BY paymentDate DESC";
                dgPayments.ItemsSource = DbContext.GetTable(sql).DefaultView;
            } catch (Exception ex) { MessageBox.Show("Ошибка загрузки платежей: " + ex.Message); }
        }

        //кнопка подать заявку
        private void Apply_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(txtAmount.Text, out int amount)) return;
            try {
                using (var conn = DbContext.GetConnection()) {
                    var cmd = new SqlCommand("usp_CreateApplication", conn) { CommandType = CommandType.StoredProcedure };
                    cmd.Parameters.AddWithValue("@ClientId", DbContext.CurrentUserId);
                    cmd.Parameters.AddWithValue("@Amount", amount);
                    cmd.ExecuteNonQuery();
                    MessageBox.Show("Заявка на займ успешно подана!");
                    LoadLoans();
                }
            } catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        //кнопка внести платеж
        private void Pay_Click(object sender, RoutedEventArgs e)
        {
            if (selectedLoanId == -1) return;
            if (!decimal.TryParse(txtPaySum.Text, out decimal sum)) {
                MessageBox.Show("Введите корректную сумму");
                return;
            }

            try {
                using (var conn = DbContext.GetConnection()) {
                    var cmd = new SqlCommand("usp_MakePayment", conn) { CommandType = CommandType.StoredProcedure };
                    cmd.Parameters.AddWithValue("@LoanId", selectedLoanId);
                    cmd.Parameters.AddWithValue("@Amount", sum);
                    
                    cmd.ExecuteNonQuery();
                    
                    MessageBox.Show("Платеж успешно принят!");
                    txtPaySum.Clear();
                    LoadLoans();
                    LoadPayments();
                }
            } catch (SqlException ex) {
                MessageBox.Show(ex.Message, "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
            } catch (Exception ex) {
                MessageBox.Show("Ошибка: " + ex.Message);
            }
        }
    }
}