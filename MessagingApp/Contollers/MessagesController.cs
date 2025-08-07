using Microsoft.AspNetCore.Mvc;
using MessagingApp.Models;
using Microsoft.EntityFrameworkCore;
using MessagingApp.Data;
using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.SignalR;
using MessagingApp.SignalR;



[ApiController]
[Route("[controller]")]
public class MessagesController : ControllerBase
{
    private readonly AppDbContext db_messages;
    private readonly IHubContext<SignalRHub> hub_messages;
    public MessagesController(AppDbContext db_messages, IHubContext<SignalRHub> hub_messages)
    {
        this.db_messages = db_messages;
        this.hub_messages = hub_messages;
    }


    [HttpGet]
    public IActionResult GetMessages()
    {
        var messages_get = db_messages.Messages.ToList();
        return Ok(messages_get);
    }


    [HttpPost]
    public async Task<IActionResult> AddMessage(Message newMessage)
    {
        db_messages.Messages.Add(newMessage);
        await db_messages.SaveChangesAsync();
        await hub_messages.Clients.All.SendAsync("ReceiveMessage", newMessage.Sender, newMessage.Receiver, newMessage.Text);
        return Ok(new { message = "Mesaj adăugat și transmis" });
    }
    [HttpGet("receive/{username}")]
    public async Task<IActionResult> ReceiveMessages(string username)
    {
        var messages = await db_messages.Messages
            .Where(m => m.Receiver == username)
            .ToListAsync();

        return Ok(messages);
    }

    [HttpDelete("delete/{username}")]
    public async Task<IActionResult> DeleteMessagesForUser(string username)
    {
        var messagesToDelete = await db_messages.Messages
            .Where(m => m.Receiver == username)
            .ToListAsync();

        if (!messagesToDelete.Any())
        {
            return NotFound("Nu există mesaje pentru acest utilizator.");
        }

        db_messages.Messages.RemoveRange(messagesToDelete);
        await db_messages.SaveChangesAsync();
        
        return Ok("Mesajele au fost șterse.");
    }
}
