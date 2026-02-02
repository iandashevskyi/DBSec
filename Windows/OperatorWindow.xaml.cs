using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.SqlClient;

using Microsoft.ML;
using Microsoft.ML.Data;
using DBSec.Data; 

using LiveCharts;
using LiveCharts.Wpf;
using LiveCharts.Defaults;

namespace DBSec.Windows
{
    public partial class OperatorWindow : Window
    {
        public OperatorWindow()
        {
            InitializeComponent();
            
            //проверка на админа(регистрация клиента или клиента и сотрудника)
            if (DbContext.IsAdmin) 
            {
                itemEmployee.Visibility = Visibility.Visible;
            }

            RefreshAll();

            txtOpName.Text = DbContext.CurrentUserFullName;
            txtOpPassport.Text = "Паспорт: " + DbContext.CurrentUserPassport;
            txtOpRole.Text = DbContext.UserRole == "Operator" ? "ОПЕРАТОР" : "АДМИНИСТРАТОР";
        }

        private void RefreshAll()
        {
            try 
            {
                //таблица займов
                dgReport.ItemsSource = DbContext.GetTable("SELECT * FROM v_Manager_LoanReport").DefaultView;
                //таблица новых заявок
                dgPendingApps.ItemsSource = DbContext.GetTable("SELECT * FROM Application WHERE status = 0").DefaultView;
            } 
            catch (Exception ex) 
            { 
                MessageBox.Show("Ошибка обновления данных: " + ex.Message); 
            }
        }

        //одобрить заявки
        private void IssueLoan_Click(object sender, RoutedEventArgs e)
        {
            if (dgPendingApps.SelectedItem is DataRowView row)
            {
                int appId = Convert.ToInt32(row["applicationId"]);
                string rateText = txtRate.Text.Replace(".", ",");
                if (!decimal.TryParse(rateText, out decimal rate)) 
                {
                    MessageBox.Show("Введите корректную ставку (например, 0,15)");
                    return;
                }

                try 
                {
                    using (var conn = DbContext.GetConnection()) 
                    {
                        var cmd = new SqlCommand("usp_IssueLoan", conn) { CommandType = CommandType.StoredProcedure };
                        cmd.Parameters.AddWithValue("@ApplicationId", appId);
                        cmd.Parameters.AddWithValue("@EmployeeId", DbContext.CurrentUserId); 
                        cmd.Parameters.AddWithValue("@Rate", rate);
                        
                        cmd.ExecuteNonQuery();
                        MessageBox.Show("Займ успешно выдан!");
                        RefreshAll();
                    }
                } 
                catch (Exception ex) { MessageBox.Show(ex.Message); }
            }
            else
            {
                MessageBox.Show("Выберите заявку из списка!");
            }
        }

        //регистрация нового клиента или сотрудника
        private void Register_Click(object sender, RoutedEventArgs e)
        {
            string type = (cbAccountType.SelectedItem as ComboBoxItem).Content.ToString();
            try 
            {
                using (var conn = DbContext.GetConnection()) 
                {
                    SqlCommand cmd;
                    string dbRole;

                    if (type == "Сотрудник") 
                    {
                        cmd = new SqlCommand("usp_AddEmployee", conn) { CommandType = CommandType.StoredProcedure };
                        cmd.Parameters.AddWithValue("@Fullname", regName.Text);
                        cmd.Parameters.AddWithValue("@Passport", regPassport.Text);
                        cmd.Parameters.AddWithValue("@Position", regPosition.Text);
                        dbRole = "EmployeeRole";
                    } 
                    else 
                    {
                        cmd = new SqlCommand("usp_AddClient", conn) { CommandType = CommandType.StoredProcedure };
                        cmd.Parameters.AddWithValue("@Fullname", regName.Text);
                        cmd.Parameters.AddWithValue("@Passport", regPassport.Text);
                        dbRole = "client";
                    }
                    cmd.ExecuteNonQuery();

                    //получить id созданной учетки
                    var idCmd = new SqlCommand("SELECT Id FROM Person WHERE Passport = @p", conn);
                    idCmd.Parameters.AddWithValue("@p", regPassport.Text);
                    int personId = Convert.ToInt32(idCmd.ExecuteScalar());

                    //создать логин в субд
                    var userCmd = new SqlCommand("usp_CreateAppUser", conn) { CommandType = CommandType.StoredProcedure };
                    userCmd.Parameters.AddWithValue("@LoginName", regLog.Text);
                    userCmd.Parameters.AddWithValue("@Password", regPass.Password);
                    userCmd.Parameters.AddWithValue("@RoleName", dbRole);
                    userCmd.Parameters.AddWithValue("@PersonId", personId);
                    userCmd.ExecuteNonQuery();

                    MessageBox.Show($"{type} успешно создан!");
                    RefreshAll();
                }
            } 
            catch (Exception ex) { MessageBox.Show("Ошибка регистрации: " + ex.Message); }
        }

        //видимость полей при выборе типа аккаунта
        private void cbAccountType_SelectionChanged(object sender, SelectionChangedEventArgs e) 
        {
            if (panelEmployee == null) return;
            var item = cbAccountType.SelectedItem as ComboBoxItem;
            panelEmployee.Visibility = (item.Content.ToString() == "Сотрудник") ? Visibility.Visible : Visibility.Collapsed;
        }

        //загрузка платежей при выборе займа
        private void dgReport_SelectionChanged(object sender, SelectionChangedEventArgs e) 
        {
            try 
            {
                if (dgReport.SelectedItem is DataRowView row) 
                {
                    int loanId = Convert.ToInt32(row["loanAgreementId"]);
                    dgPayments.ItemsSource = DbContext.GetTable($"SELECT * FROM Payment WHERE loanId = {loanId}").DefaultView;
                }
            } 
            catch { }
        }

        //кнопка кластеризации
        private void Analyze_Click(object sender, RoutedEventArgs e)
        {
            RunClustering();
        }

        private void RunClustering()
        {
            try 
            {
                //получить данные фич из sql
                DataTable dtF = DbContext.GetTable("SELECT * FROM v_ClientFeatures");
                if (dtF.Rows.Count < 3) 
                { 
                    MessageBox.Show("Недостаточно данных"); 
                    return; 
                }

                var dataList = new List<ClientFeatureData>();
                foreach (DataRow r in dtF.Rows) 
                {
                    dataList.Add(new ClientFeatureData {
                        ClientId = Convert.ToSingle(r["ClientId"]),
                        TotalApps = Convert.ToSingle(r["TotalApps"]),
                        ApprovalRate = Convert.ToSingle(r["ApprovalRate"]),
                        AvgLoanAmount = Convert.ToSingle(r["AvgLoanAmount"]),
                        OverdueCount = Convert.ToSingle(r["OverdueCount"]),
                        TotalPaid = Convert.ToSingle(r["TotalPaid"])
                    });
                }

                //K-Means
                var mlContext = new MLContext(seed: 0);
                var trainingData = mlContext.Data.LoadFromEnumerable(dataList);
                
                var pipeline = mlContext.Transforms.Concatenate("Features", 
                    "TotalApps", "ApprovalRate", "AvgLoanAmount", "OverdueCount", "TotalPaid")
                    .Append(mlContext.Transforms.NormalizeMinMax("Features"))
                    .Append(mlContext.Clustering.Trainers.KMeans("Features", numberOfClusters: 3));

                var model = pipeline.Fit(trainingData);
                var predictor = mlContext.Model.CreatePredictionEngine<ClientFeatureData, ClusterPrediction>(model);
                
                //словарь результатов
                var clusterResults = dataList.ToDictionary(
                    c => (int)c.ClientId, 
                    c => (int)predictor.Predict(c).SelectedClusterId
                );

                //обновление DataGrid
                DataView dv = (DataView)dgReport.ItemsSource;
                DataTable reportDt = dv.Table.Copy();
                if (!reportDt.Columns.Contains("Cluster")) 
                    reportDt.Columns.Add("Cluster", typeof(string));

                foreach (DataRow row in reportDt.Rows) 
                {
                    int cid = Convert.ToInt32(row["ClientId"]);
                    if (clusterResults.ContainsKey(cid)) 
                    {
                        row["Cluster"] = clusterResults[cid] switch { 
                            1 => "Надежный", 
                            2 => "Рисковый", 
                            3 => "Проблемный", 
                            _ => "Обычный" 
                        };
                    }
                }
                dgReport.ItemsSource = null;
                dgReport.ItemsSource = reportDt.DefaultView;

                //график
                ChartClusters.Series.Clear();
                var groups = dataList.GroupBy(d => predictor.Predict(d).SelectedClusterId);
                
                foreach (var g in groups) 
                {
                    var pts = new ChartValues<ObservablePoint>();
                    foreach (var p in g) 
                    {
                        pts.Add(new ObservablePoint(p.OverdueCount, p.TotalPaid));
                    }
                    
                    ChartClusters.Series.Add(new ScatterSeries 
                    { 
                        Title = $"Группа {g.Key}", 
                        Values = pts, 
                        MaxPointShapeDiameter = 15,
                        MinPointShapeDiameter = 15
                    });
                }
                
                MessageBox.Show("Анализ завершен");
            } 
            catch (Exception ex) { MessageBox.Show("Ошибка ML: " + ex.Message); }
        }

        //поиск
        private void Search_Click(object sender, RoutedEventArgs e) 
        {
            string f = txtSearch.Text.Trim();
            if (string.IsNullOrEmpty(f)) { RefreshAll(); return; }
            
            try 
            {
                string sql = $"SELECT * FROM v_Manager_LoanReport WHERE Fullname LIKE N'%{f}%' OR Passport LIKE '%{f}%'";
                dgReport.ItemsSource = DbContext.GetTable(sql).DefaultView;
            } 
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        //сброс поиска
        private void ResetSearch_Click(object sender, RoutedEventArgs e) 
        { 
            txtSearch.Clear(); 
            RefreshAll(); 
        }

        private bool _isDataVisible = true; // Состояние по умолчанию

        private void UpdateUserInfoDisplay()
        {
            if (_isDataVisible)
            {
                // Детерминированное отображение данных из контекста
                txtOpName.Text = DbContext.CurrentUserFullName;
                txtOpPassport.Text = "Паспорт: " + DbContext.CurrentUserPassport;
                txtOpRole.Text = DbContext.IsAdmin ? "АДМИНИСТРАТОР" : "ОПЕРАТОР";
                btnToggleMask.Content = "🔒"; // Индикация возможности скрыть
            }
            else
            {
                // Применение маскирования (статические заполнители)
                txtOpName.Text = "*****************";
                txtOpPassport.Text = "Паспорт: **********";
                txtOpRole.Text = "[СКРЫТО]";
                btnToggleMask.Content = "👁"; // Индикация возможности отобразить
            }
        }

        // Обработчик события нажатия
        private void btnToggleMask_Click(object sender, RoutedEventArgs e)
        {
            _isDataVisible = !_isDataVisible; // Инверсия состояния
            UpdateUserInfoDisplay();
        }
    }
}