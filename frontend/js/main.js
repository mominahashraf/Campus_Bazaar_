// A shared, HTML-escaped study-answer renderer for the full AI page and floating study bot.
(function () {
    const escape = value => String(value ?? "").replace(/[&<>"']/g, ch => ({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[ch]));
    function inline(value) {
        const codeParts=[];
        const text=String(value??"").replace(/`([^`\n]+)`/g,(_,code)=>{
            const marker="\uE000"+codeParts.length+"\uE001";
            codeParts.push("<code>"+escape(code)+"</code>");
            return marker;
        });
        return escape(text)
          .replace(/\*\*([^*\n]+)\*\*/g,"<strong>$1</strong>")
          .replace(/__([^_\n]+)__/g,"<strong>$1</strong>")
          .replace(/\*([^*\n]+)\*/g,"<em>$1</em>")
          .replace(/\uE000(\d+)\uE001/g,(_,i)=>codeParts[Number(i)] || "");
    }
    function render(value) {
        const lines=String(value??"").replace(/\r\n?/g,"\n").split("\n");
        const out=[]; let list="",paragraph=[];
        const flushParagraph=()=>{if(paragraph.length){out.push("<p>"+paragraph.map(inline).join("<br>")+"</p>");paragraph=[];}};
        const closeList=()=>{if(list){out.push("</"+list+">");list="";}};
        const flush=()=>{flushParagraph();closeList();};
        const cells=line=>line.trim().replace(/^\||\|$/g,"").split("|").map(x=>x.trim());
        for(let i=0;i<lines.length;i++){
            const raw=lines[i],line=raw.trim();
            if(/^\x60\x60\x60/.test(line)){
                flush();let code=[];
                while(++i<lines.length&&!/^\s*\x60\x60\x60/.test(lines[i]))code.push(lines[i]);
                out.push("<pre><code>"+escape(code.join("\n"))+"</code></pre>");continue;
            }
            if(!line){flush();continue;}
            if(line.includes("|") && i+1<lines.length && /^\s*\|?\s*:?-{3,}:?\s*\|/.test(lines[i+1]) && cells(lines[i+1]).every(c=>/^:?-{3,}:?$/.test(c))){
                flush();const head=cells(line);i++;
                out.push('<div class="cb-ai-table-scroll"><table><thead><tr>'+head.map(c=>"<th>"+inline(c)+"</th>").join("")+"</tr></thead><tbody>");
                while(i+1<lines.length && lines[i+1].includes("|") && cells(lines[i+1]).length===head.length){
                    const row=cells(lines[++i]);out.push("<tr>"+row.map(c=>"<td>"+inline(c)+"</td>").join("")+"</tr>");
                }
                out.push("</tbody></table></div>");continue;
            }
            let match=line.match(/^(#{1,6})\s+(.+)$/);
            if(match){flush();out.push("<h"+(match[1].length<3?3:4)+">"+inline(match[2])+"</h"+(match[1].length<3?3:4)+">");continue;}
            if(/^[-*_]{3,}$/.test(line)){flush();out.push("<hr>");continue;}
            match=line.match(/^([-*+])\s+(.+)$/)||line.match(/^(\d+[.)])\s+(.+)$/);
            if(match){flushParagraph();const type=/^\d/.test(match[1])?"ol":"ul";if(list!==type){closeList();out.push("<"+type+">");list=type;}out.push("<li>"+inline(match[2])+"</li>");continue;}
            if(line.startsWith("> ")){flush();out.push("<blockquote>"+inline(line.slice(2))+"</blockquote>");continue;}
            closeList();paragraph.push(line);
        }
        flush();return out.join("");
    }
    window.CampusAiCheckVersion = async function(base) {
        const res=await fetch(base+"/",{cache:"no-store"});
        if(!res.ok) throw Error("AI service unavailable. Run RUN_ML.bat.");
        const health=await res.json();
        if(health.build!=="CB-AI-R2") {
            const error=Error("An older AI service is still using port 8000. Close its terminal and run RUN_ML.bat from the updated project folder.");
            error.staleAi=true;
            throw error;
        }
        return health;
    };
    window.CampusAiMarkdown = render;
    window.CampusAiRender = function(target, data) {
        if(!target)return;
        const value=typeof data==="string"?{answer:data}:data||{};
        target.classList.add("cb-formatted-answer");
        target.innerHTML=render(value.answer || value.reply || value.response || "No answer returned.");
        if(value.mode){
            const mode=document.createElement("div");
            mode.className="cb-ai-answer-mode";
            mode.textContent=String(value.mode)+(value.notice?" · "+String(value.notice):"");
            target.appendChild(mode);
        }
    };
})();

document.addEventListener("DOMContentLoaded", function () {
    let overlay = document.getElementById("academic-transition-overlay");

    if (!overlay) {
        overlay = document.createElement("div");
        overlay.id = "academic-transition-overlay";
        overlay.innerHTML = `
            <div class="transition-curtain"></div>
            <div class="transition-content">
                <div class="transition-badge">CB</div>
                <div class="transition-text">Campus Bazaar</div>
            </div>
        `;
        document.body.appendChild(overlay);
    }

    overlay.classList.add("active");
    setTimeout(() => {
        overlay.classList.remove("active");
    }, 250);

    const links = document.querySelectorAll("a[href]");

    links.forEach((link) => {
        link.addEventListener("click", function (e) {
            const href = this.getAttribute("href");

            if (
                !href ||
                href.startsWith("#") ||
                href.startsWith("javascript:") ||
                href.startsWith("http") ||
                href.startsWith("/api") ||
                this.target === "_blank"
            ) {
                return;
            }

            e.preventDefault();

            document.body.classList.add("page-exiting");
            overlay.classList.add("active");

            setTimeout(() => {
                window.location.href = href;
            }, 180);
        });
    });

    const currentPage = decodeURIComponent(window.location.pathname.split("/").pop() || "").toLowerCase();
    const isAuthOrLanding =
        currentPage === "" ||
        currentPage === "index.html" ||
        currentPage === "home page.html" ||
        currentPage === "login.html";
    const isFullAiPage = currentPage === "ai-assistant.html";

    const globalWidgetStyles = document.createElement("style");
    globalWidgetStyles.textContent = `
        .cb-policy-banner {
            background: #fff9db;
            border-bottom: 2px solid #ffd84d;
            color: #153e63;
            font-family: Arial, Helvetica, sans-serif;
            font-size: 12.5px;
            padding: 9px 18px;
            display: flex;
            align-items: center;
            justify-content: center;
            gap: 12px;
            position: relative;
            z-index: 95;
        }
        .cb-policy-badge {
            background: #153e63;
            color: #ffd84d;
            font-weight: 800;
            font-size: 10px;
            text-transform: uppercase;
            padding: 3px 8px;
            border-radius: 4px;
            letter-spacing: 0.4px;
            flex-shrink: 0;
        }
        .cb-policy-close {
            background: transparent;
            border: none;
            color: #153e63;
            font-weight: 800;
            font-size: 14px;
            cursor: pointer;
            padding: 0 6px;
            margin-left: auto;
        }

        .cb-ai-launcher {
            position: fixed;
            right: 24px;
            bottom: 24px;
            z-index: 9990;
            background: #153e63;
            color: #ffffff;
            border: 2px solid #ffd84d;
            border-radius: 999px;
            padding: 12px 18px;
            display: flex;
            align-items: center;
            gap: 10px;
            font-family: Arial, Helvetica, sans-serif;
            font-size: 13px;
            font-weight: 800;
            cursor: pointer;
            box-shadow: 0 10px 26px rgba(21, 62, 99, 0.28);
            transition: transform 0.2s, background 0.2s;
        }
        .cb-ai-launcher:hover {
            transform: translateY(-2px);
            background: #0e2e4c;
        }
        .cb-ai-launcher-dot {
            width: 26px;
            height: 26px;
            border-radius: 50%;
            background: #ffd84d;
            color: #153e63;
            display: grid;
            place-items: center;
            font-weight: 900;
            font-size: 11px;
        }

        .cb-ai-drawer {
            position: fixed;
            right: 24px;
            bottom: 84px;
            width: 350px;
            max-width: calc(100vw - 32px);
            background: #ffffff;
            border: 1px solid #e0e5ea;
            border-top: 4px solid #ffd84d;
            border-radius: 14px;
            box-shadow: 0 16px 38px rgba(21, 62, 99, 0.22);
            display: none;
            flex-direction: column;
            overflow: hidden;
            z-index: 9991;
            font-family: Arial, Helvetica, sans-serif;
        }
        .cb-ai-drawer.open {
            display: flex;
        }
        .cb-ai-header {
            background: #153e63;
            color: #ffffff;
            padding: 13px 16px;
            display: flex;
            align-items: center;
            justify-content: space-between;
        }
        .cb-ai-header-title {
            font-size: 14px;
            font-weight: 800;
            display: flex;
            align-items: center;
            gap: 8px;
        }
        .cb-ai-header-sub {
            font-size: 11px;
            color: #ffd84d;
            font-weight: 700;
        }
        .cb-ai-close {
            background: transparent;
            border: none;
            color: #ffffff;
            font-size: 16px;
            font-weight: 800;
            cursor: pointer;
        }
        .cb-ai-messages {
            height: 270px;
            overflow-y: auto;
            padding: 14px;
            background: #f1f3f5;
            display: flex;
            flex-direction: column;
            gap: 10px;
            font-size: 13px;
            line-height: 1.45;
        }
        .cb-ai-msg {
            padding: 10px 12px;
            border-radius: 10px;
            max-width: 86%;
            word-wrap: break-word;
            white-space: pre-wrap;
        }
        .cb-formatted-answer { text-align:left; white-space:normal; overflow-wrap:anywhere; line-height:1.65; min-width:0; max-width:100%; }
        .cb-formatted-answer h3,.cb-formatted-answer h4 { color:#153e63; margin:12px 0 7px; line-height:1.3; letter-spacing:0; }
        .cb-formatted-answer h3 { font-size:1.15em; }
        .cb-formatted-answer h4 { font-size:1.04em; }
        .cb-formatted-answer h3:first-child,.cb-formatted-answer p:first-child { margin-top:0; }
        .cb-formatted-answer p { margin:8px 0; }
        .cb-formatted-answer ul,.cb-formatted-answer ol { margin:7px 0 10px; padding-left:1.4em; }
        .cb-formatted-answer li { margin:3px 0; }
        .cb-formatted-answer code { background:#edf3f8; color:#153e63; padding:2px 4px; border-radius:4px; font-size:0.92em; white-space:pre-wrap; }
        .cb-formatted-answer pre { background:#102b43; color:#f8fafc; padding:10px; border-radius:8px; overflow-x:auto; margin:10px 0; }
        .cb-formatted-answer pre code { color:inherit;background:transparent;white-space:pre;padding:0; }
        .cb-formatted-answer blockquote { border-left:3px solid #e8bf24; margin:8px 0; padding:7px 11px; color:#43566a;background:#f4f7fa; }
        .cb-ai-table-scroll { max-width:100%; overflow-x:auto; }
        .cb-formatted-answer table { border-collapse:collapse; width:100%; min-width:240px; }
        .cb-formatted-answer th,.cb-formatted-answer td { border:1px solid #dbe4ec; padding:6px; text-align:left; vertical-align:top; }
        .cb-formatted-answer th { background:#e8f1fa; color:#153e63; }
        .cb-ai-answer-mode { color:#667989; border-top:1px solid #e3e9ee; padding-top:7px; margin-top:12px; font-size:11px; line-height:1.4; }
        .cb-ai-msg.bot {
            background: #ffffff;
            color: #252a30;
            border: 1px solid #e0e5ea;
            align-self: flex-start;
        }
        .cb-ai-msg.user {
            background: #153e63;
            color: #ffffff;
            align-self: flex-end;
        }
        .cb-ai-form {
            display: flex;
            gap: 8px;
            padding: 10px;
            background: #ffffff;
            border-top: 1px solid #e0e5ea;
        }
        .cb-ai-input {
            flex: 1;
            height: 38px;
            border: 1px solid #e0e5ea;
            border-radius: 8px;
            padding: 0 12px;
            font-size: 13px;
            outline: none;
        }
        .cb-ai-input:focus {
            border-color: #153e63;
        }
        .cb-ai-send {
            background: #ffd84d;
            color: #153e63;
            border: none;
            border-radius: 8px;
            padding: 0 14px;
            height: 38px;
            font-size: 12px;
            font-weight: 800;
            cursor: pointer;
        }
        .cb-ai-send:hover {
            background: #ffcd24;
        }
    `;
    document.head.appendChild(globalWidgetStyles);

    if (!isAuthOrLanding && sessionStorage.getItem("cb_policy_dismissed") !== "1") {
        const navbar = document.querySelector(".navbar");
        const banner = document.createElement("div");
        banner.className = "cb-policy-banner";
        banner.innerHTML = `
            <span class="cb-policy-badge">Academic Policy</span>
            <span>All shared files are moderated: upload only verified text-based <strong>.pdf</strong>, <strong>.docx</strong>, or <strong>.pptx</strong> documents strictly <strong>below 1 MB</strong>.</span>
            <button type="button" class="cb-policy-close" aria-label="Dismiss policy notice">&times;</button>
        `;

        if (navbar && navbar.parentNode) {
            navbar.parentNode.insertBefore(banner, navbar.nextSibling);
        } else {
            document.body.insertBefore(banner, document.body.firstChild);
        }

        const closeBtn = banner.querySelector(".cb-policy-close");
        if (closeBtn) {
            closeBtn.addEventListener("click", function () {
                banner.remove();
                sessionStorage.setItem("cb_policy_dismissed", "1");
            });
        }
    }

    if (!isAuthOrLanding && !isFullAiPage) {
        const launcher = document.createElement("button");
        launcher.type = "button";
        launcher.className = "cb-ai-launcher";
        launcher.setAttribute("aria-label", "Open Campus Bazaar AI Study Assistant");
        launcher.innerHTML = `
            <span class="cb-ai-launcher-dot">AI</span>
            <span>Ask Study Bot</span>
        `;

        const drawer = document.createElement("div");
        drawer.className = "cb-ai-drawer";
        drawer.innerHTML = `
            <div class="cb-ai-header">
                <div>
                    <div class="cb-ai-header-title">Campus Bazaar AI</div>
                    <div class="cb-ai-header-sub">DS &bull; SE &bull; BDA &bull; APC Hybrid Helper</div>
                </div>
                <button type="button" class="cb-ai-close" id="cbAiCloseBtn" aria-label="Close AI chat">&times;</button>
            </div>
            <div class="cb-ai-messages" id="cbAiMessages">
                <div class="cb-ai-msg bot">
                    Assalam-o-Alaikum! Ask me anything—from uploaded course notes to general coding, theory, or exam questions.
                </div>
            </div>
            <form class="cb-ai-form" id="cbAiForm">
                <input type="text" class="cb-ai-input" id="cbAiInput" placeholder="Ask any study question..." required>
                <button type="submit" class="cb-ai-send">Ask</button>
            </form>
        `;

        document.body.appendChild(launcher);
        document.body.appendChild(drawer);

        const closeDrawerBtn = drawer.querySelector("#cbAiCloseBtn");
        const aiForm = drawer.querySelector("#cbAiForm");
        const aiInput = drawer.querySelector("#cbAiInput");
        const aiMessages = drawer.querySelector("#cbAiMessages");

        launcher.addEventListener("click", function () {
            drawer.classList.toggle("open");
            if (drawer.classList.contains("open") && aiInput) {
                aiInput.focus();
            }
        });

        if (closeDrawerBtn) {
            closeDrawerBtn.addEventListener("click", function () {
                drawer.classList.remove("open");
            });
        }

        function appendBotMessage(text, isUser) {
            if (!aiMessages) return;
            const bubble = document.createElement("div");
            bubble.className = isUser ? "cb-ai-msg user" : "cb-ai-msg bot";
            if (isUser) bubble.textContent = text;
            else window.CampusAiRender(bubble,text);
            aiMessages.appendChild(bubble);
            aiMessages.scrollTop = aiMessages.scrollHeight;
            return bubble;
        }

        function generateLocalStudyReply() {
            return "AI service is offline. Keep the AI/ML terminal window open, then retry. If it has stopped, double-click RUN_ML.bat.";
        }

        if (aiForm && aiInput) {
            aiForm.addEventListener("submit", async function (e) {
                e.preventDefault();
                const question = String(aiInput.value || "").trim();
                if (!question) return;

                appendBotMessage(question, true);
                aiInput.value = "";
                const thinkingBubble = appendBotMessage("Thinking...", false);

                const mlServiceUrl = (typeof API_CONFIG !== "undefined" && API_CONFIG.ML_SERVICE_URL)
                    ? API_CONFIG.ML_SERVICE_URL
                    : "http://localhost:8000";

                const mainApiUrl = (typeof API_CONFIG !== "undefined" && API_CONFIG.MAIN_API_URL)
                    ? API_CONFIG.MAIN_API_URL
                    : ((typeof APP_CONFIG !== "undefined" && APP_CONFIG.API_BASE_URL) ? APP_CONFIG.API_BASE_URL : "http://localhost:5195");

                try {
                    if(window.CampusAiCheckVersion) await window.CampusAiCheckVersion(mlServiceUrl);
                    const response = await fetch(`${mlServiceUrl}/ask-ai`, {
                        method: "POST",
                        headers: { "Content-Type": "application/json" },
                        body: JSON.stringify({
                            question: question,
                            department: "ALL",
                            top_k: 4
                        })
                    });

                    if (!response.ok) throw new Error("ML service returned error");

                    const data = await response.json();
                    const reply = data.answer || data.reply || data.response || generateLocalStudyReply(question);
                    if (thinkingBubble) window.CampusAiRender(thinkingBubble,{...data,answer:reply});
                } catch (mlErr) {
                    if(mlErr.staleAi) {
                        if(thinkingBubble)window.CampusAiRender(thinkingBubble,mlErr.message);
                        return;
                    }
                    try {
                        const token = (sessionStorage.getItem("cb_token") || localStorage.getItem("cb_token")) || sessionStorage.getItem("campus_bazaar_token");
                        const headers = { "Content-Type": "application/json" };
                        if (token) headers["Authorization"] = `Bearer ${token}`;

                        const fallbackRes = await fetch(`${mainApiUrl}/api/ai/ask`, {
                            method: "POST",
                            headers: headers,
                            body: JSON.stringify({ question: question, prompt: question })
                        });

                        if (!fallbackRes.ok) throw new Error("Main API AI unavailable");

                        const fallbackPayload = await fallbackRes.json();
                        const fallbackData=fallbackPayload.data||fallbackPayload;
                        const reply = fallbackData.answer || fallbackData.reply || fallbackData.response || generateLocalStudyReply(question);
                        if (thinkingBubble) window.CampusAiRender(thinkingBubble,{...fallbackData,answer:reply});
                    } catch (apiErr) {
                        if (thinkingBubble) window.CampusAiRender(thinkingBubble,generateLocalStudyReply());
                    }
                }
            });
        }
    }
});