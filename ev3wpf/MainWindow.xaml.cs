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
        private const string MysqlConnectionString =  "Server=localhost;Port=3306;Database=ev3_db;User ID=root;Password='';";

        private SerialPort? _portaEv3;
        public MainWindow()
        {
            InitializeComponent();
        }
        private async void BtnConectar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // 1. Testa conexão com o MySQL
                await using var conn = new MySqlConnection(MysqlConnectionString);
                await conn.OpenAsync();

               // 2. Lista as portas COM disponíveis no sistema
                string[] portasDisponiveis = SerialPort.GetPortNames();
                if (portasDisponiveis.Length == 0)
                {
                    TxtStatus.Text = "MySQL OK, mas nenhuma porta COM foi encontrada no sistema.";
                    MessageBox.Show(
                        "Nenhuma porta COM foi encontrada. Pareie o EV3 por Bluetooth no Windows e confira o Gerenciador de Dispositivos.",
                        "Porta COM não encontrada",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                string portaCom = TxtPortaCom.Text.Trim();
                if (string.IsNullOrWhiteSpace(portaCom))
                {
                    portaCom = portasDisponiveis[0];
                    TxtPortaCom.Text = portaCom;
                }

                // 3. Abre a porta COM escolhida
                _portaEv3 = new SerialPort(portaCom, 9600)
                {
                    NewLine = "\n",
                    ReadTimeout = 2000
                };
                _portaEv3.DataReceived += Ev3Port_DataReceived;
                _portaEv3.Open();

                TxtStatus.Text = $"Conectado ao EV3 ({portaCom}) e ao MySQL. Portas: {string.Join(", ", portasDisponiveis)}";
            }
            catch (PlatformNotSupportedException ex)
            {
                TxtStatus.Text = "Erro de plataforma ao usar SerialPort.";
                MessageBox.Show(
                    $"O ambiente atual não suporta SerialPort nativamente: {ex.Message}\n\n" +
                    "Verifique se o projeto usa <TargetFramework>net8.0-windows</TargetFramework> (ou similar) e se está a correr nativamente no Windows.",
                    "Erro de Plataforma",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                TxtStatus.Text = $"Erro ao conectar: {ex.Message}";
                MessageBox.Show($"Erro ao conectar: {ex.Message}", "Erro",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }

            TxtStatus.Text = "Conectado ao EV3 (COM3) e ao MySQL.";
           
           
        }

        private void Ev3Port_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            if (_portaEv3 is null || !_portaEv3.IsOpen) return;

            string linha = _portaEv3.ReadLine().Trim();

            _ = Dispatcher.InvokeAsync(async () =>
            {
                TxtLeituraSensor.Text = linha;
                if (double.TryParse(linha, out double valor))
                {
                    await SalvarLeituraMySqlAsync("IN1", valor, null);
                }
            });
        }

        private async void BtnMoverMotor_Click(object sender, RoutedEventArgs e)
        {
            if (_portaEv3 is null || !_portaEv3.IsOpen)
            {
                MessageBox.Show("Conecte ao EV3 primeiro.");
                return;
            }

            // Exemplo de envio textual/serial; para comandos binários nativos do firmware EV3,
            // utilize o protocolo Direct Command ou uma lib .NET compatível com EV3.
            string comando = "MOTOR_A_FWD";
            _portaEv3.WriteLine(comando);

            await SalvarLeituraMySqlAsync("OUT_A", 0, comando);
            TxtStatus.Text = $"Comando '{comando}' enviado e registrado.";
        }

        private static async Task SalvarLeituraMySqlAsync(string porta, double valor, string? comando)
        {
            const string sql = @"
                INSERT INTO telemetria_ev3 (porta_sensor, valor_sensor, comando_enviado)
                VALUES (@porta, @valor, @comando);";

            await using var conn = new MySqlConnection(MysqlConnectionString);
            await conn.OpenAsync();

            await using var cmd = new MySqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@porta", porta);
            cmd.Parameters.AddWithValue("@valor", valor);
            cmd.Parameters.AddWithValue("@comando", (object?)comando ?? DBNull.Value);

            await cmd.ExecuteNonQueryAsync();
        }

        protected override void OnClosed(EventArgs e)
        {
            if (_portaEv3 is { IsOpen: true })
            {
                _portaEv3.DataReceived -= Ev3Port_DataReceived;
                _portaEv3.Close();
                _portaEv3.Dispose();
            }
            base.OnClosed(e);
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