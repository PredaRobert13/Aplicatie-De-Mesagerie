using Microsoft.AspNetCore.SignalR;
using MessagingApp.Data;
using MessagingApp.Models;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using System.Linq;
namespace MessagingApp.SignalR
{
    public class SendMessageDto
    {
        public string Sender { get; set; } = "";
        public string Receiver { get; set; } = "";
        public string Text { get; set; } = "";
    }

    public class SignalRHub : Hub
    {   private readonly AppDbContext _context;
        private static readonly ConcurrentDictionary<string, string> ConnToUser = new();
        public SignalRHub(AppDbContext context) => _context = context;
        private string ResolveUserId()
        {
            var http = Context.GetHttpContext();
            var qUser = http?.Request.Query["user"].ToString();
            if (string.IsNullOrWhiteSpace(qUser))
                throw new HubException("Missing user parameter in query.");

            return qUser;
        }
        public override async Task OnConnectedAsync()
        {
            var user = ResolveUserId();
            ConnToUser[Context.ConnectionId] = user;
            await Groups.AddToGroupAsync(Context.ConnectionId, user);
            var pendingDto = await _context.Messages
                .Where(m => m.Receiver.ToLower() == user)   
                .OrderBy(m => m.Id)                      
                .Select(m => new SendMessageDto
                {
                    Sender = m.Sender,
                    Receiver = m.Receiver,
                    Text = m.Text
                })
                .ToListAsync();
            if (pendingDto.Count > 0)
            {
                await Clients.Group(user).SendAsync("ReceivePendingMessages", pendingDto);
            }

            await base.OnConnectedAsync();
        }
        public override async Task OnDisconnectedAsync(Exception? exception)
        {
            if (ConnToUser.TryRemove(Context.ConnectionId, out var user))
            {
                await Groups.RemoveFromGroupAsync(Context.ConnectionId, user);
            }
            await base.OnDisconnectedAsync(exception);
        }
        public async Task SendMessage(SendMessageDto dto)
        {
            if (dto == null ||string.IsNullOrWhiteSpace(dto.Sender) || string.IsNullOrWhiteSpace(dto.Receiver) ||string.IsNullOrWhiteSpace(dto.Text))
            {
                throw new HubException("Mesaj invalid.");
            }

            var receiver = dto.Receiver.ToLowerInvariant();
            var receiverOnline = ConnToUser.Values.Any(v => v == receiver);

            if (receiverOnline)
            {
                await Clients.Group(receiver).SendAsync("ReceiveMessage", dto);
            }
            else
            {
                _context.Messages.Add(new Message
                {
                    Sender = dto.Sender,
                    Receiver = dto.Receiver,
                    Text = dto.Text,
                    Timestamp = DateTime.Now
                });
                await _context.SaveChangesAsync();
            }

            await Clients.Caller.SendAsync("MessageSentAck", dto.Sender, dto.Receiver);
        }
        public async Task<List<SendMessageDto>> GetAndDeleteMissedMessages(string receiver)
        {
                if (string.IsNullOrWhiteSpace(receiver))
                throw new HubException("Receiver is required.");
            var user = receiver.ToLowerInvariant();
            var list = await _context.Messages
                .Where(m => m.Receiver.ToLower() == user)
                .OrderBy(m => m.Id)
                .Select(m => new SendMessageDto
                {
                    Sender = m.Sender,
                    Receiver = m.Receiver,
                    Text = m.Text
                })
                .ToListAsync();
            if (list.Count > 0)
            {
                var toDelete = _context.Messages.Where(m => m.Receiver.ToLower() == user);
                _context.Messages.RemoveRange(toDelete);
                await _context.SaveChangesAsync();
            }
            return list;
        }
        public Task<List<SendMessageDto>> GetMissedMessages(string receiver)
            => GetAndDeleteMissedMessages(receiver);
    }
}
