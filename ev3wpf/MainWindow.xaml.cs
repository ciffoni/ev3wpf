using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.IO.Ports;
using System.Text.Json;
using System.Threading.Tasks;
using MySqlConnector;

namespace ev3wpf
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    /// 
    public sealed class ComandoMotorDto
    {
        public string Acao { get; set; } = "mover";
        public string Motor { get; set; } = "A";
        public int Velocidade { get; set; } = 50;
        public double Segundos { get; set; } = 1.5;
    }
    public partial class MainWindow : Window
    {
        private const string MysqlConnectionString =  "Server=localhost;Port=3306;Database=ev3_db;User ID=root;Password=sua_senha;";

        private SerialPort? _portaEv3;
        public MainWindow()
        {
            InitializeComponent();
        }
        private async void BtnMoverMotor_Click(object sender, RoutedEventArgs e)
        {
            if (_portaEv3 is null || !_portaEv3.IsOpen)
            {
                MessageBox.Show("Conecte ao EV3 antes de enviar comandos.", "Aviso",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var comando = new ComandoMotorDto
                {
                    Acao = "mover",
                    Motor = "A",
                    Velocidade = 50,
                    Segundos = 1.5
                };

                string jsonComando = JsonSerializer.Serialize(comando);
                _portaEv3.WriteLine(jsonComando);

                string resumoComando = $"MOVER_A_VEL_{comando.Velocidade}_{comando.Segundos}S";
                await RegistrarComandoMySqlAsync("OUT_A", comando.Velocidade, resumoComando);

                TxtStatus.Text = $"Comando enviado: {jsonComando}";
            }
            catch (Exception ex)
            {
                TxtStatus.Text = $"Falha ao enviar comando: {ex.Message}";
            }
        }

        private async void BtnPararMotor_Click(object sender, RoutedEventArgs e)
        {
            if (_portaEv3 is null || !_portaEv3.IsOpen) return;

            var comando = new ComandoMotorDto { Acao = "parar", Motor = "A", Velocidade = 0, Segundos = 0 };
            string jsonComando = JsonSerializer.Serialize(comando);
            _portaEv3.WriteLine(jsonComando);

            await RegistrarComandoMySqlAsync("OUT_A", 0, "PARAR_A");
            TxtStatus.Text = "Comando de parada enviado.";
        }

        private static async Task RegistrarComandoMySqlAsync(string porta, double valor, string comandoEnviado)
        {
            const string sql = @"
                INSERT INTO telemetria_ev3 (porta_sensor, valor_sensor, comando_enviado)
                VALUES (@porta, @valor, @comando);";

            await using var conn = new MySqlConnection(MysqlConnectionString);
            await conn.OpenAsync();

            await using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@porta", porta);
            cmd.Parameters.AddWithValue("@valor", valor);
            cmd.Parameters.AddWithValue("@comando", comandoEnviado);

            await cmd.ExecuteNonQueryAsync();
        }
    }
}