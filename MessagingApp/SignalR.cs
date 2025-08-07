using Microsoft.AspNetCore.SignalR;
using MessagingApp.Data;
using MessagingApp.Models;
using System.Threading.Tasks;

namespace MessagingApp.SignalR
{
    public class SignalRHub : Hub
    {
        private readonly AppDbContext _context;

        public SignalRHub(AppDbContext context)
        {
            _context = context;
        }

        public async Task SendMessage(string sender, string receiver, string text)
        {
            var message = new Message
            {
                Sender = sender,
                Receiver = receiver,
                Text = text,
                Timestamp = DateTime.Now
            };

            _context.Messages.Add(message);
            await _context.SaveChangesAsync();

            await Clients.All.SendAsync("ReceiveMessage", sender, receiver, text);
        }
    }
}
