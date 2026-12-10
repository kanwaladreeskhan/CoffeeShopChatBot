using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CoffeeServer
{
    internal class Program
    {
        private const int Port = 8888;
        private static readonly ConcurrentBag<string> Orders = new ConcurrentBag<string>();
        private static int _clientCounter = 0;

        static void Main(string[] args)
        {
            RunServerAsync().GetAwaiter().GetResult();
        }

        private static async Task RunServerAsync()
        {
            var listener = new TcpListener(IPAddress.Any, Port);
            listener.Start();

            Console.WriteLine("================================================");
            Console.WriteLine("   Coffee Shop Chatbot Server (Port " + Port + ")");
            Console.WriteLine("================================================");
            Console.WriteLine("Waiting for client connections...\n");

            while (true)
            {
                TcpClient client = await listener.AcceptTcpClientAsync();
                int clientId = Interlocked.Increment(ref _clientCounter);
                Task unused = Task.Run(() => HandleClientAsync(client, clientId));
            }
        }

        private static async Task HandleClientAsync(TcpClient client, int clientId)
        {
            string remoteEndPoint = "Unknown";
            try
            {
                if (client.Client != null && client.Client.RemoteEndPoint != null)
                {
                    remoteEndPoint = client.Client.RemoteEndPoint.ToString();
                }
            }
            catch
            {
                // Ignore remote endpoint lookup issues
            }

            Console.WriteLine("[Device #" + clientId + " connected from " + remoteEndPoint + "]");

            try
            {
                using (client)
                using (NetworkStream stream = client.GetStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                using (var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true })
                {
                    await writer.WriteLineAsync(
                        "Bot >> Welcome to Coffee Shop! Type 'menu' to view coffees, or send an order like 'Latte' or 'Mocha'."
                    );

                    string line;
                    while ((line = await reader.ReadLineAsync()) != null)
                    {
                        string message = line.Trim();
                        if (string.IsNullOrWhiteSpace(message))
                        {
                            continue;
                        }

                        Console.WriteLine("Device #" + clientId + " >> " + message);

                        string reply = GenerateBotReply(message, clientId);
                        await writer.WriteLineAsync("Bot >> " + reply);
                    }
                }
            }
            catch (IOException)
            {
                // Client closed connection
            }
            catch (Exception ex)
            {
                Console.WriteLine("[Error on Device #" + clientId + ": " + ex.Message + "]");
            }
            finally
            {
                Console.WriteLine("[Device #" + clientId + " disconnected]\n");
            }
        }

        private static string GenerateBotReply(string input, int clientId)
        {
            string lower = input.ToLowerInvariant();

            if (lower == "hi" || lower == "hello" || lower == "hey" || lower == "salam")
            {
                return "Hello! Welcome to Coffee Shop. Type 'menu' or tell me which coffee you'd like to order.";
            }

            if (lower.Contains("menu"))
            {
                return "Menu: Espresso ($3.00), Americano ($3.50), Latte ($4.50), Cappuccino ($4.50), Mocha ($5.00). Type a coffee name to order!";
            }

            string[] coffees = new string[] { "espresso", "americano", "latte", "cappuccino", "mocha" };
            string matchedCoffee = coffees.FirstOrDefault(c => lower.Contains(c));

            if (matchedCoffee != null)
            {
                string formattedCoffee = char.ToUpperInvariant(matchedCoffee[0]) + matchedCoffee.Substring(1);
                string orderRecord = "Device #" + clientId + ": " + formattedCoffee + " (\"" + input + "\")";
                Orders.Add(orderRecord);

                Console.WriteLine("[ORDER SAVED] " + orderRecord + " | Total Orders: " + Orders.Count);
                return "Order confirmed for " + formattedCoffee + " (Device #" + clientId + ")! Being prepared now.";
            }

            if (lower == "orders" || lower == "my orders")
            {
                return "Total coffee orders placed so far: " + Orders.Count + ".";
            }

            if (lower == "bye" || lower == "exit" || lower == "quit")
            {
                return "Thanks for ordering from Coffee Shop! Have a great day.";
            }

            return "Got '" + input + "'. Type 'menu' to see options or send a coffee name like 'Latte' or 'Mocha'.";
        }
    }
}