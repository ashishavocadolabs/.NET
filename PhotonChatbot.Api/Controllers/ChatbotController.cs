using Microsoft.AspNetCore.Mvc;
using PhotonChatbot.Api.Core;
using PhotonChatbot.Api.Pipelines;
using PhotonChatbot.Api.Retrieval;
using PhotonChatbot.Api.Services;

namespace PhotonChatbot.Api.Controllers
{
    [ApiController]
    public class ChatbotController : ControllerBase
    {
        private readonly CoreOrchestrator _orchestrator;
        private readonly ShippingService _shippingService;
        private readonly AuthService _authService;
        private readonly IConfiguration _config;

        public ChatbotController(CoreOrchestrator orchestrator, ShippingService shippingService,
            AuthService authService, IConfiguration config)
        {
            _orchestrator = orchestrator;
            _shippingService = shippingService;
            _authService = authService;
            _config = config;
        }

        public class ChatRequest
        {
            public string Message { get; set; } = "";
        }

        [HttpGet("/")]
        public ContentResult Home()
        {
            var name = _authService.GetLoggedUserNameAsync().Result ?? "User";
            var html = GetChatHtml(name);
            return Content(html, "text/html");
        }

        [HttpPost("/chat")]
        public async Task<IActionResult> Chat([FromBody] ChatRequest request)
        {
            var result = await _orchestrator.HandleChatAsync(request.Message);
            return Ok(result);
        }

        [HttpPost("/reset")]
        public IActionResult Reset()
        {
            CoreOrchestrator.ResetState();
            return Ok(new { status = "reset done" });
        }

        [HttpGet("/favicon.ico")]
        public IActionResult Favicon() => Ok(new { });

        [HttpGet("/download-label")]
        public async Task<IActionResult> DownloadLabel([FromQuery] string tracking_no)
        {
            var result = await _shippingService.PrintLabelAsync(tracking_no);
            var statusCode = 0;
            if (result.TryGetValue("statusCode", out var sc))
            {
                if (sc is System.Text.Json.JsonElement je) int.TryParse(je.ToString(), out statusCode);
                else int.TryParse(sc?.ToString(), out statusCode);
            }

            if (statusCode != 200)
            {
                var msg = result.TryGetValue("message", out var m) ? m?.ToString() : "Label not available";
                return Ok(new { error = msg });
            }

            if (!result.TryGetValue("data", out var dataObj))
                return Ok(new { error = "No label data returned" });

            string? pdfBase64 = null;
            if (dataObj is System.Text.Json.JsonElement dataJe)
            {
                if (dataJe.ValueKind == System.Text.Json.JsonValueKind.Object && dataJe.TryGetProperty("fileData", out var fd))
                    pdfBase64 = fd.GetString();
                else if (dataJe.ValueKind == System.Text.Json.JsonValueKind.String)
                    pdfBase64 = dataJe.GetString();
            }

            if (string.IsNullOrEmpty(pdfBase64))
                return Ok(new { error = "Label file not found" });

            var pdfBytes = Convert.FromBase64String(pdfBase64);
            return File(pdfBytes, "application/pdf", $"label_{tracking_no}.pdf");
        }

        [HttpPost("/rag/ingest")]
        public IActionResult RagIngest([FromQuery] bool force = false)
        {
            try
            {
                var result = IngestionPipeline.IngestDocuments(force);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return Ok(new { status = "error", message = ex.Message });
            }
        }

        [HttpPost("/rag/upload")]
        public async Task<IActionResult> RagUpload(IFormFile file)
        {
            if (file == null || !file.FileName.EndsWith(".txt"))
                return Ok(new { status = "error", message = "Only .txt files are supported." });

            var safeName = Path.GetFileName(file.FileName);
            var kbDir = RagConfig.KnowledgeBaseDir;
            Directory.CreateDirectory(kbDir);
            var dest = Path.Combine(kbDir, safeName);

            using (var stream = new FileStream(dest, FileMode.Create))
                await file.CopyToAsync(stream);

            var result = IngestionPipeline.IngestDocuments();
            return Ok(new { status = "uploaded", file = safeName, ingestion = result });
        }

        [HttpGet("/rag/stats")]
        public IActionResult RagStats()
        {
            try
            {
                var stats = VectorStore.GetStoreStats();
                var files = Directory.Exists(RagConfig.KnowledgeBaseDir)
                    ? Directory.GetFiles(RagConfig.KnowledgeBaseDir, "*.txt").Select(Path.GetFileName).ToList()
                    : new List<string?>();
                stats["knowledge_base_files"] = files;
                return Ok(stats);
            }
            catch (Exception ex)
            {
                return Ok(new { status = "error", message = ex.Message });
            }
        }

        [HttpGet("/api/Chatbot/ping")]
        public IActionResult Ping() => Ok("PhotonChatbot API is running.");

        private static string GetChatHtml(string name)
        {
            return @"<!DOCTYPE html>
<html>
<head>
<title>Photon AI Assistant</title>
<meta name=""viewport"" content=""width=device-width, initial-scale=1.0"">
<style>
@import url('https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&display=swap');
*{box-sizing:border-box}
body{margin:0;font-family:'Inter','Segoe UI',sans-serif;font-size:15px;-webkit-font-smoothing:antialiased}
.chat-button{position:fixed;bottom:24px;right:24px;width:52px;height:52px;border-radius:50%;background:linear-gradient(135deg,#1a3a4a,#2f6f6f);color:white;display:flex;align-items:center;justify-content:center;cursor:pointer;font-size:24px;transition:all .25s cubic-bezier(.4,0,.2,1);z-index:1000;overflow:visible;box-shadow:0 4px 16px rgba(31,78,78,.35),0 2px 6px rgba(0,0,0,.1)}
.chat-button svg{width:22px;height:22px;stroke:white}
.chat-button.voice-active::before,.chat-button.voice-active::after{content:'';position:absolute;width:100%;height:100%;border-radius:50%;z-index:-1}
.chat-button.voice-active::before{padding:4px;background:conic-gradient(#00f2fe,#00c6ff,#00f2fe,#00ffcc,#00f2fe);animation:rotateRing 3s linear infinite;mask:linear-gradient(#000 0 0) content-box,linear-gradient(#000 0 0);-webkit-mask:linear-gradient(#000 0 0) content-box,linear-gradient(#000 0 0);-webkit-mask-composite:xor;mask-composite:exclude}
.chat-button.voice-active::after{border:2px solid #00f2fe;animation:rippleWave 2s infinite}
.chat-button.voice-active{animation:premiumPulse 1.6s infinite ease-in-out;box-shadow:0 0 10px #00f2fe,0 0 20px #00c6ff,0 0 40px #00f2fe}
@keyframes rotateRing{0%{transform:rotate(0)}100%{transform:rotate(360deg)}}
@keyframes rippleWave{0%{transform:scale(1);opacity:.8}70%{transform:scale(1.6);opacity:0}100%{transform:scale(1.6);opacity:0}}
@keyframes premiumPulse{0%{transform:scale(1);box-shadow:0 0 5px #00f2fe,0 0 15px #00f2fe}50%{transform:scale(1.08);box-shadow:0 0 20px #00f2fe,0 0 40px #00f2fe,0 0 80px rgba(0,242,254,.8)}100%{transform:scale(1);box-shadow:0 0 5px #00f2fe,0 0 15px #00f2fe}}
.chat-button:hover{transform:translateY(-1px) scale(1.04);box-shadow:0 6px 24px rgba(31,78,78,.45),0 3px 10px rgba(0,0,0,.15)}
.chat-box{position:fixed;bottom:96px;right:24px;width:400px;height:580px;background:#fff;border-radius:16px;box-shadow:0 20px 50px rgba(0,0,0,.12),0 8px 24px rgba(0,0,0,.08),0 0 0 1px rgba(0,0,0,.04);display:none;flex-direction:column;overflow:hidden;opacity:0;transform:translateY(16px) scale(.96);transition:all .3s cubic-bezier(.4,0,.2,1)}
.chat-box.active{opacity:1;transform:translateY(0) scale(1)}
.chat-header{height:54px;background:linear-gradient(135deg,#1a3a4a 0%,#234e52 50%,#1f4648 100%);color:white;display:flex;align-items:center;padding:0 12px;font-weight:600;position:relative;overflow:visible;box-shadow:0 1px 6px rgba(0,0,0,.08);flex-shrink:0;gap:10px}
.chat-header::after{content:'';position:absolute;bottom:0;left:0;right:0;height:1px;background:linear-gradient(90deg,transparent,rgba(255,255,255,.12),transparent)}
.header-brand{display:flex;align-items:center;gap:10px;flex:1;min-width:0}
.header-avatar{width:32px;height:32px;border-radius:8px;background:url('/static/photon-img.jpg') center/cover no-repeat;border:1.5px solid rgba(255,255,255,.25);flex-shrink:0}
.header-info{display:flex;flex-direction:column;min-width:0}
.header-title{font-size:13.5px;font-weight:600;letter-spacing:.2px;line-height:1.2}
.header-status{display:flex;align-items:center;gap:4px;font-size:11px;font-weight:400;color:rgba(255,255,255,.7);line-height:1.2}
.status-dot{width:6px;height:6px;border-radius:50%;background:#4ade80;flex-shrink:0;animation:statusPulse 2s ease-in-out infinite}
@keyframes statusPulse{0%,100%{opacity:1}50%{opacity:.5}}
.header-actions{display:flex;align-items:center;gap:2px;flex-shrink:0}
.header-icon{width:30px;height:30px;display:flex;align-items:center;justify-content:center;cursor:pointer;transition:all .2s ease;border-radius:6px}
.header-icon svg{width:16px;height:16px;stroke:rgba(255,255,255,.85);stroke-width:2;fill:none;transition:all .2s ease}
.header-icon:hover{background:rgba(255,255,255,.1)}
.header-icon:hover svg{stroke:#fff}
.header-icon.spin svg{animation:rotateRestart .6s linear}
@keyframes rotateRestart{from{transform:rotate(0)}to{transform:rotate(360deg)}}
.chat-messages{flex:1;padding:20px 16px;overflow-y:auto;background:#f8f9fb;color:#000;position:relative;z-index:1;scroll-behavior:smooth}
.chat-messages::-webkit-scrollbar{width:4px}
.chat-messages::-webkit-scrollbar-track{background:transparent}
.chat-messages::-webkit-scrollbar-thumb{background:rgba(47,111,111,.2);border-radius:10px}
.chat-messages::-webkit-scrollbar-thumb:hover{background:rgba(47,111,111,.4)}
.chat-messages::before{content:'';position:fixed;inset:0;background:url('/static/photon-img.jpg') center center no-repeat;background-size:280px;opacity:.04;pointer-events:none;z-index:0}
.bot-row{display:flex;align-items:flex-start;gap:8px;margin-bottom:14px;animation:fadeIn .3s ease}
.bot-avatar{width:28px;height:28px;border-radius:8px;background:url('/static/photon-img.jpg') center/cover no-repeat;border:1.5px solid #2f6f6f;flex-shrink:0;margin-top:2px;box-shadow:0 1px 4px rgba(47,111,111,.15)}
.bot-avatar.thinking{animation:aiPulse 1.4s ease-in-out infinite}
@keyframes aiPulse{0%{transform:scale(1);box-shadow:0 0 0 rgba(47,111,111,0)}50%{transform:scale(1.08);box-shadow:0 0 12px rgba(47,111,111,.4)}100%{transform:scale(1);box-shadow:0 0 0 rgba(47,111,111,0)}}
.bot-content{display:flex;flex-direction:column;max-width:calc(100% - 40px)}
.bot{background:#fff;color:#1e2d2d;padding:14px 18px;border-radius:4px 16px 16px 16px;margin-bottom:8px;font-size:13.5px;line-height:1.6;max-width:100%;border:1px solid #eaedee;box-shadow:0 1px 3px rgba(0,0,0,.03);position:relative;z-index:5;word-wrap:break-word;letter-spacing:.1px}
.user{background:linear-gradient(135deg,#2f6f6f,#1f5050);color:white;padding:11px 16px;border-radius:16px 16px 4px 16px;margin-left:auto;margin-bottom:12px;font-size:13.5px;line-height:1.5;max-width:75%;width:fit-content;word-wrap:break-word;box-shadow:0 2px 8px rgba(31,78,78,.15);position:relative;z-index:5;animation:fadeIn .25s ease;letter-spacing:.1px}
@keyframes fadeIn{from{opacity:0;transform:translateY(8px)}to{opacity:1;transform:translateY(0)}}
.typing span{height:6px;width:6px;background:#2f6f6f;border-radius:50%;display:inline-block;margin:0 2px;animation:bounce 1.4s infinite}
.typing span:nth-child(2){animation-delay:.2s}
.typing span:nth-child(3){animation-delay:.4s}
@keyframes bounce{0%,80%,100%{transform:scale(0)}40%{transform:scale(1)}}
.sending{background:linear-gradient(135deg,#2f6f6f,#1a4a4a);color:white;padding:8px 16px;border-radius:18px 18px 4px 18px;margin-left:auto;margin-bottom:12px;font-size:13px;width:fit-content;display:flex;align-items:center;gap:6px;box-shadow:0 3px 8px rgba(0,0,0,.12);animation:fadeIn .2s ease}
.sending span{width:5px;height:5px;background:rgba(255,255,255,.8);border-radius:50%;display:inline-block;animation:sendBounce 1.2s infinite}
.sending span:nth-child(2){animation-delay:.2s}
.sending span:nth-child(3){animation-delay:.4s}
@keyframes sendBounce{0%,80%,100%{transform:scale(0)}40%{transform:scale(1)}}
.chat-input{display:flex;padding:10px 12px;background:#fff;gap:8px;position:relative;border-radius:0 0 16px 16px;border-top:1px solid #eef0f2;align-items:center;flex-shrink:0}
.chat-input::before{content:'';position:absolute;top:0;left:0;height:2px;width:100%;background:linear-gradient(90deg,transparent,rgba(47,111,111,.3),transparent);animation:subtleSlide 3s linear infinite;opacity:.6}
@keyframes subtleSlide{0%{transform:translateX(-100%)}100%{transform:translateX(100%)}}
.chat-input input{flex:1;padding:9px 16px;border-radius:22px;border:1px solid #dde2e6;outline:none;font-size:13px;font-family:'Inter',sans-serif;background:#f5f7f8;transition:all .2s ease;color:#1a2b2b;min-width:0}
.chat-input input:focus{border-color:#2f6f6f;background:#fff;box-shadow:0 0 0 2px rgba(47,111,111,.06)}
.chat-input input::placeholder{color:#a0aab3;font-size:13px}
.chat-input button{width:36px;height:36px;min-width:36px;border-radius:50%;border:none;cursor:pointer;display:flex;align-items:center;justify-content:center;transition:all .2s ease;flex-shrink:0;padding:0;position:relative;overflow:hidden}
.chat-input button svg{width:16px;height:16px;flex-shrink:0}
.chat-input .mic-btn{background:#f0f3f5;border:1.5px solid #d0d7dc}
.chat-input .mic-btn svg{stroke:#5a6a7a;stroke-width:2}
.chat-input .mic-btn:hover{background:#e6eef0;border-color:#2f6f6f}
.chat-input .mic-btn:hover svg{stroke:#2f6f6f}
.chat-input .mic-btn.voice-on{background:#2f6f6f;border-color:#2f6f6f}
.chat-input .mic-btn.voice-on svg{stroke:white}
.chat-input .send-btn{background:#2f6f6f}
.chat-input .send-btn svg{stroke:white;width:15px;height:15px}
.chat-input .send-btn:hover{background:#245858;transform:scale(1.05)}
.options-wrapper{display:flex;flex-wrap:wrap;margin-top:6px;gap:6px;padding:2px}
.option-btn{display:flex;flex-direction:column;align-items:center;justify-content:center;width:calc(50% - 4px);padding:16px 10px;border-radius:12px;border:1px solid #e2e8f0;background:#fff;font-size:12.5px;font-family:'Inter',sans-serif;font-weight:500;color:#1a3a4a;cursor:pointer;transition:all .2s cubic-bezier(.4,0,.2,1);box-shadow:0 1px 3px rgba(0,0,0,.04),0 1px 2px rgba(0,0,0,.02);text-align:center;word-break:break-word;white-space:normal;line-height:1.4;position:relative;z-index:10;gap:8px;letter-spacing:.2px}
.option-btn svg{width:20px;height:20px;stroke:#2f6f6f;stroke-width:1.75;transition:all .2s ease}
.option-btn:hover{transform:translateY(-1px);border-color:#2f6f6f;background:#f0f7f7;box-shadow:0 4px 16px rgba(31,78,78,.12)}
.option-btn:hover svg{stroke:#1a4a4a}
.option-btn:active{transform:scale(.98);background:linear-gradient(135deg,#1a3a4a,#2f6f6f);color:white;border-color:transparent}
.option-btn:active svg{stroke:white}
.tooltip{position:relative}
.tooltip-text{position:absolute;bottom:130%;left:50%;transform:translateX(-50%) translateY(5px);background:#1a3a4a;color:#fff;padding:5px 10px;font-size:11px;font-weight:500;border-radius:6px;white-space:nowrap;opacity:0;pointer-events:none;transition:all .2s ease;box-shadow:0 4px 12px rgba(0,0,0,.2);z-index:2}
.tooltip-text::after{content:'';position:absolute;top:100%;left:50%;transform:translateX(-50%);border-width:5px;border-style:solid;border-color:#1a3a4a transparent transparent transparent}
.tooltip:hover .tooltip-text{opacity:1;transform:translateX(-50%) translateY(0)}
.tooltip-bottom .tooltip-text{top:46px;bottom:auto;transform:translateX(-50%)}
.tooltip-bottom .tooltip-text::after{top:-10px;bottom:auto;border-color:transparent transparent #1a3a4a transparent}
.bot-typing-row{display:flex;align-items:flex-end;gap:10px;margin-bottom:14px}
.bot-typing{background:#fff;padding:10px 16px;border-radius:18px;display:inline-flex;align-items:center;gap:4px;box-shadow:0 1px 4px rgba(0,0,0,.06);border:1px solid #e8ecef}
.chat-hi-bubble{position:fixed;bottom:90px;right:24px;display:flex;align-items:center;gap:10px;background:#fff;color:#1a2b2b;padding:10px 16px;border-radius:14px;font-size:13px;box-shadow:0 6px 24px rgba(0,0,0,.1),0 0 0 1px rgba(0,0,0,.04);opacity:0;transform:translateY(16px) scale(.92);transition:all .3s cubic-bezier(.4,0,.2,1);border:none}
.chat-hi-avatar{width:26px;height:26px;border-radius:8px;background:url('/static/photon-img.jpg') center/cover no-repeat;border:1.5px solid #2f6f6f;flex-shrink:0}
.chat-hi-bubble::after{content:'';position:absolute;bottom:-6px;right:22px;border-width:6px;border-style:solid;border-color:#fff transparent transparent transparent;filter:drop-shadow(0 1px 1px rgba(0,0,0,.05))}
svg{width:16px;height:16px;stroke:currentColor;stroke-width:2;fill:none;flex-shrink:0}
.service-card{width:100%;text-align:left;padding:2px 0}
.service-title{font-weight:600;font-size:12.5px;margin-bottom:8px;word-break:break-word;color:#1a3a4a;letter-spacing:.2px}
.service-row{display:flex;justify-content:space-between;font-size:11.5px;color:#4a6060;gap:8px}
.service-row span{display:flex;align-items:center;gap:4px}
@media(max-width:480px){.chat-box{width:calc(100vw - 16px);height:calc(100vh - 120px);right:8px;bottom:80px;border-radius:16px}}
</style>
</head>
<body>
<div class=""chat-hi-bubble"" id=""chatHi"">
<div class=""chat-hi-avatar""></div>
<div><b>Photon AI</b><br><span style=""font-size:12px;color:#5a6a6a"">How can I assist you?</span></div>
</div>
<div class=""chat-button"" id=""chatBtn"" onclick=""toggleChat()"">
<svg viewBox=""0 0 24 24"" fill=""none""><path d=""M21 15a4 4 0 0 1-4 4H7l-4 3V7a4 4 0 0 1 4-4h10a4 4 0 0 1 4 4z"" stroke=""currentColor"" stroke-width=""2""/></svg>
</div>
<div class=""chat-box"" id=""chatBox"">
<div class=""chat-header"">
<div class=""header-brand"">
<div class=""header-avatar""></div>
<div class=""header-info""><div class=""header-title"">Photon AI</div><div class=""header-status""><span class=""status-dot""></span>Online</div></div>
</div>
<div class=""header-actions"">
<div class=""header-icon tooltip tooltip-bottom"" onclick=""resetChat(this)""><svg viewBox=""0 0 24 24""><path d=""M21 12a9 9 0 1 1-3-6.7""/><polyline points=""21 3 21 9 15 9""/></svg><span class=""tooltip-text"">Restart</span></div>
<div class=""header-icon tooltip tooltip-bottom"" onclick=""closeChat()""><svg viewBox=""0 0 24 24""><path d=""M18 6L6 18M6 6l12 12""/></svg><span class=""tooltip-text"">Close</span></div>
</div>
</div>
<div class=""chat-messages"" id=""messages"">
<div class=""bot-row"">
<div class=""bot-avatar""></div>
<div class=""bot-content"">
<div class=""bot"">Welcome, <b>" + name + @"</b>. I'm your <b>Photon AI Assistant</b> for logistics operations.<br><br>How can I help you today?</div>
<div class=""options-wrapper"">
<button class=""option-btn"" onclick=""sendOption('create shipment','Create Shipment')""><svg viewBox=""0 0 24 24""><path d=""M3 7l9-4 9 4-9 4-9-4z""/><path d=""M3 7v10l9 4 9-4V7""/></svg>Create Shipment</button>
<button class=""option-btn"" onclick=""sendOption('quote','Get Quote')""><svg viewBox=""0 0 24 24""><circle cx=""12"" cy=""12"" r=""10""/><path d=""M8 12h8M12 8v8""/></svg>Get Quote</button>
<button class=""option-btn"" onclick=""sendOption('tracking','Track Shipment')""><svg viewBox=""0 0 24 24""><rect x=""1"" y=""3"" width=""15"" height=""13""/><polygon points=""16,8 20,8 23,11 23,16 16,16""/><circle cx=""5.5"" cy=""18.5"" r=""2.5""/><circle cx=""18.5"" cy=""18.5"" r=""2.5""/></svg>Track Shipment</button>
<button class=""option-btn"" onclick=""sendOption('print label','Print Label')""><svg viewBox=""0 0 24 24""><rect x=""6"" y=""9"" width=""12"" height=""8""/><path d=""M6 9V5h12v4""/><path d=""M9 17h6""/></svg>Print Label</button>
</div>
</div>
</div>
</div>
<div class=""chat-input"">
<button class=""mic-btn"" onclick=""toggleVoice()"" title=""Mic""><svg viewBox=""0 0 24 24""><rect x=""9"" y=""2"" width=""6"" height=""12"" rx=""3""></rect><path d=""M5 10v2a7 7 0 0 0 14 0v-2""></path><line x1=""12"" y1=""19"" x2=""12"" y2=""22""></line></svg></button>
<input type=""text"" id=""messageInput"" placeholder=""Type a message..."" onkeydown=""if(event.key==='Enter'){sendMessage();}"">
<button class=""send-btn"" onclick=""sendMessage()"" title=""Send""><svg viewBox=""0 0 24 24""><line x1=""22"" y1=""2"" x2=""11"" y2=""13""></line><polygon points=""22 2 15 22 11 13 2 9 22 2""></polygon></svg></button>
</div>
</div>
<script>
const USER_NAME='" + name + @"';
let hiInterval=null;
function toggleChat(){let box=document.getElementById('chatBox');let bubble=document.getElementById('chatHi');if(box.classList.contains('active')){box.classList.remove('active');setTimeout(()=>{box.style.display='none'},300);startHiBubble()}else{box.style.display='flex';setTimeout(()=>{box.classList.add('active')},10);if(bubble)bubble.style.display='none';if(hiInterval)clearInterval(hiInterval)}}
function showTyping(){let m=document.getElementById('messages');let row=document.createElement('div');row.className='bot-typing-row';row.id='typing';let av=document.createElement('div');av.className='bot-avatar thinking';let t=document.createElement('div');t.className='bot-typing';t.innerHTML='<div class=""typing""><span></span><span></span><span></span></div>';row.appendChild(av);row.appendChild(t);m.appendChild(row);m.scrollTop=m.scrollHeight}
async function sendMessage(){let input=document.getElementById('messageInput');let message=input.value.trim();if(!message)return;let m=document.getElementById('messages');let u=document.createElement('div');u.className='user';u.innerText=message;m.appendChild(u);input.value='';let s=document.createElement('div');s.className='sending';s.id='sendingBubble';s.innerHTML='Sending <span></span><span></span><span></span>';m.appendChild(s);m.scrollTop=m.scrollHeight;let response=await fetch('/chat',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({message:message})});let data=await response.json();let bubble=document.getElementById('sendingBubble');if(bubble)bubble.remove();showTyping();setTimeout(()=>{removeTyping();renderBotResponse(data)},500)}
function renderBotResponse(data){let m=document.getElementById('messages');let row=document.createElement('div');row.className='bot-row';let av=document.createElement('div');av.className='bot-avatar';let content=document.createElement('div');content.className='bot-content';let b=document.createElement('div');b.className='bot';b.innerHTML=data.response||'Something went wrong.';content.appendChild(b);if(data.options&&data.options.length>0){let w=document.createElement('div');w.className='options-wrapper';data.options.forEach(option=>{let btn=document.createElement('button');btn.className='option-btn';btn.innerHTML=option.label;btn.onclick=function(){w.remove();sendOption(option.value,option.label)};w.appendChild(btn)});content.appendChild(w)}row.appendChild(av);row.appendChild(content);m.appendChild(row);m.scrollTop=m.scrollHeight}
async function sendOption(value,label){let m=document.getElementById('messages');let t=document.createElement('div');t.innerHTML=label;let clean=t.textContent.trim().replace(/\s+/g,' ');m.innerHTML+='<div class=""user"">'+clean+'</div>';showTyping();let response=await fetch('/chat',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({message:value})});let data=await response.json();removeTyping();renderBotResponse(data)}
function removeTyping(){let t=document.getElementById('typing');if(t){let av=t.querySelector('.bot-avatar');if(av)av.classList.remove('thinking');t.remove()}}
let recognition;let listening=false;let wakeWord='hey photon';
function toggleVoice(){let chatLogo=document.getElementById('chatBtn');let micBtn=document.querySelector('.mic-btn');if(listening){recognition.stop();listening=false;chatLogo.classList.remove('voice-active');if(micBtn)micBtn.classList.remove('voice-on')}else{startVoice();chatLogo.classList.add('voice-active');if(micBtn)micBtn.classList.add('voice-on')}}
function startVoice(){if(!('webkitSpeechRecognition' in window)){alert('Speech not supported');return}recognition=new webkitSpeechRecognition();recognition.lang='en-US';recognition.continuous=true;recognition.interimResults=false;listening=true;recognition.start();recognition.onresult=function(e){let transcript=e.results[e.results.length-1][0].transcript.toLowerCase().trim();if(transcript.length<3)return;if(transcript.includes(wakeWord)){speakText('Yes '+USER_NAME+', I am listening.');return}document.getElementById('messageInput').value=transcript;sendMessage()}}
function speakText(text){if(!text)return;if(recognition&&listening)recognition.stop();window.speechSynthesis.cancel();let speech=new SpeechSynthesisUtterance(text);speech.lang='en-US';speech.rate=1;speech.onend=function(){if(listening)recognition.start()};window.speechSynthesis.speak(speech)}
function closeChat(){let box=document.getElementById('chatBox');box.classList.remove('active');setTimeout(()=>{box.style.display='none'},300)}
let resetInProgress=false;
async function resetChat(el){if(resetInProgress)return;resetInProgress=true;if(el){el.classList.add('spin');setTimeout(()=>{el.classList.remove('spin')},600)}if(recognition&&listening){recognition.stop();listening=false;document.getElementById('chatBtn').classList.remove('voice-active')}let m=document.getElementById('messages');m.innerHTML='<div class=""bot-row""><div class=""bot-avatar""></div><div class=""bot-content""><div class=""bot"">Welcome, <b>'+USER_NAME+'</b>. I\'m your <b>Photon AI Assistant</b> for logistics operations.<br><br>How can I help you today?</div><div class=""options-wrapper""><button class=""option-btn"" onclick=""sendOption(\'create shipment\',\'Create Shipment\')""><svg viewBox=""0 0 24 24""><path d=""M3 7l9-4 9 4-9 4-9-4z""/><path d=""M3 7v10l9 4 9-4V7""/></svg>Create Shipment</button><button class=""option-btn"" onclick=""sendOption(\'quote\',\'Get Quote\')""><svg viewBox=""0 0 24 24""><circle cx=""12"" cy=""12"" r=""10""/><path d=""M8 12h8M12 8v8""/></svg>Get Quote</button><button class=""option-btn"" onclick=""sendOption(\'tracking\',\'Track Shipment\')""><svg viewBox=""0 0 24 24""><rect x=""1"" y=""3"" width=""15"" height=""13""/><polygon points=""16,8 20,8 23,11 23,16 16,16""/><circle cx=""5.5"" cy=""18.5"" r=""2.5""/><circle cx=""18.5"" cy=""18.5"" r=""2.5""/></svg>Track Shipment</button><button class=""option-btn"" onclick=""sendOption(\'print label\',\'Print Label\')""><svg viewBox=""0 0 24 24""><rect x=""6"" y=""9"" width=""12"" height=""8""/><path d=""M6 9V5h12v4""/><path d=""M9 17h6""/></svg>Print Label</button></div></div></div>';await fetch('/reset',{method:'POST'});setTimeout(()=>{resetInProgress=false},800)}
function startHiBubble(){const bubble=document.getElementById('chatHi');function animate(){bubble.style.display='flex';setTimeout(()=>{bubble.style.opacity=1;bubble.style.transform='translateY(0) scale(1)'},50);setTimeout(()=>{bubble.style.opacity=0;bubble.style.transform='translateY(15px) scale(0.9)'},4500)}animate();hiInterval=setInterval(animate,8000)}
startHiBubble();
</script>
</body>
</html>";
        }
    }
}