namespace BookStoreServer
{
    internal class Program
    {
        static async Task Main(string[] args)
        {
            var server = new Server();
            await server.Start();
        }
    }
}
