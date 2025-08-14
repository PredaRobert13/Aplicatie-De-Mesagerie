using Microsoft.AspNetCore.SignalR;
using MessagingApp.Data;
using MessagingApp.Models;
using Microsoft.EntityFrameworkCore;
using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore.Metadata.Internal;


namespace MessagingApp.SignalR
{
    public class SignalRHub : Hub
    {
        private readonly AppDbContext _context;
        private static readonly ConcurrentDictionary<string, int> OnlineUsers = new();
        private static readonly ConcurrentDictionary<string, string> ConnToUser = new();
 
        public SignalRHub(AppDbContext context) => _context = context;
 
        public override Task OnConnectedAsync()
        {
            var http = Context.GetHttpContext();
            var username = http?.Request.Query["user"].ToString();
 
            if (!string.IsNullOrWhiteSpace(username))
            {
                ConnToUser[Context.ConnectionId] = username!;
                OnlineUsers.AddOrUpdate(username!, 1, (_, old) => old + 1);
            }
 
            return base.OnConnectedAsync();
        }
 
        public override Task OnDisconnectedAsync(Exception? exception)
        {
            if (ConnToUser.TryRemove(Context.ConnectionId, out var user))
            {
                if (OnlineUsers.TryGetValue(user, out var count))
                {
                    var newCount = Math.Max(0, count - 1);
                    if (newCount == 0) OnlineUsers.TryRemove(user, out _);
                    else OnlineUsers[user] = newCount;
                }
            }
            return base.OnDisconnectedAsync(exception);
        }
 
        public async Task<List<Message>> GetAndDeleteMissedMessages(string receiver)
        {
            var list = await _context.Messages
                .Where(m => m.Receiver == receiver)
                .OrderBy(m => m.Timestamp)
                .AsNoTracking()
                .ToListAsync();
 
            if (list.Count == 0) return list;
 
            var ids = list.Select(m => m.Id).ToList();
            var toDelete = await _context.Messages
                .Where(m => ids.Contains(m.Id))
                .ToListAsync();
 
            _context.Messages.RemoveRange(toDelete);
            await _context.SaveChangesAsync();
            return list;
        }
        public Task<List<Message>> GetMissedMessages(string receiver)
    => GetAndDeleteMissedMessages(receiver);

        public async Task SendMessage(string sender, string receiver, string text)
        {
            var receiverOnline = OnlineUsers.TryGetValue(receiver, out var cnt) && cnt > 0;
 
            if (receiverOnline)
            {
                await Clients.All.SendAsync("ReceiveMessage", sender, receiver, text);
                return;
            }
 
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