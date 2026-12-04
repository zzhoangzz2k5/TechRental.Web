// Floating dual-mode chat widget: "Chat với AI" + "Chat với nhân viên"
(function () {
    "use strict";

    const root = document.getElementById("trChatRoot");
    if (!root) return;

    const fab = document.getElementById("trChatFab");
    const fabUnread = document.getElementById("trChatFabUnread");
    const staffTabUnread = document.getElementById("trStaffTabUnread");
    const panel = document.getElementById("trChatPanel");
    const closeBtn = document.getElementById("trChatClose");
    const statusSub = document.getElementById("trChatStatusSub");

    const modeAiBtn = document.getElementById("trModeAiBtn");
    const modeStaffBtn = document.getElementById("trModeStaffBtn");
    const aiPane = document.getElementById("trAiPane");
    const staffPane = document.getElementById("trStaffPane");
    const switchToStaffLink = document.getElementById("trSwitchToStaffLink");

    const aiMessagesEl = document.getElementById("trAiMessages");
    const aiSuggestionsEl = document.getElementById("trAiSuggestions");
    const aiForm = document.getElementById("trAiForm");
    const aiInput = document.getElementById("trAiInput");
    const aiSendBtn = document.getElementById("trAiSendBtn");

    const staffMessagesEl = document.getElementById("trStaffMessages");
    const staffSessionBar = document.getElementById("trStaffSessionBar");
    const staffLeaveBtn = document.getElementById("trStaffLeaveBtn");
    const staffGuestFields = document.getElementById("trStaffGuestFields");
    const staffGuestName = document.getElementById("trStaffGuestName");
    const staffGuestEmail = document.getElementById("trStaffGuestEmail");
    const staffError = document.getElementById("trStaffError");
    const staffForm = document.getElementById("trStaffForm");
    const staffInput = document.getElementById("trStaffInput");

    const isAuthenticatedCustomer = root.dataset.authenticated === "true";
    let currentMode = "ai";
    let isOpen = false;
    let staffConversationId = null;
    let staffHasConversation = false;
    let hubConnection = null;
    let pollTimerId = null;

    const AI_STORAGE_KEY = "techrental.ai.chat.v2";
    let aiHistory = [];

    function escapeHtml(str) {
        return String(str || "").replace(/[&<>"']/g, function (ch) {
            return { "&": "&amp;", "<": "&lt;", ">": "&gt;", "\"": "&quot;", "'": "&#39;" }[ch];
        });
    }

    // Safely render bold (**...**), italic (*...*), inline code, and line breaks without clickable raw route URLs.
    function formatRichText(text) {
        let html = escapeHtml(text);
        html = html.replace(/\[([^\]]+)\]\(\/[^)]+\)/g, "$1");
        html = html.replace(/\*\*([^*]+)\*\*/g, "<strong>$1</strong>");
        html = html.replace(/\*([^*]+)\*/g, "<em>$1</em>");
        html = html.replace(/`([^`]+)`/g, "<code>$1</code>");
        return html.replace(/\n/g, "<br>");
    }

    function appendAiBubble(role, text, save) {
        const bubble = document.createElement("div");
        bubble.className = "tr-chat-bubble " + (role === "user" ? "from-user" : "from-ai");
        bubble.innerHTML = '<div class="tr-bubble-author">' + (role === "user" ? "Bạn" : "Trợ lý AI TechRental") + '</div><div class="tr-bubble-text">' + formatRichText(text) + "</div>";
        aiMessagesEl.appendChild(bubble);
        aiMessagesEl.scrollTop = aiMessagesEl.scrollHeight;

        if (save) {
            aiHistory.push({ role: role === "user" ? "user" : "model", content: text });
            if (aiHistory.length > 12) aiHistory = aiHistory.slice(-12);
            try {
                window.sessionStorage.setItem(AI_STORAGE_KEY, JSON.stringify(aiHistory));
            } catch { }
        }
    }

    function renderAiSuggestions(suggestions) {
        aiSuggestionsEl.innerHTML = "";
        if (!Array.isArray(suggestions) || suggestions.length === 0) return;
        suggestions.forEach(function (q) {
            const btn = document.createElement("button");
            btn.type = "button";
            btn.className = "tr-chat-chip";
            btn.textContent = q;
            btn.addEventListener("click", function () {
                sendAiQuestion(q);
            });
            aiSuggestionsEl.appendChild(btn);
        });
    }

    function initAiGreeting() {
        try {
            const saved = JSON.parse(window.sessionStorage.getItem(AI_STORAGE_KEY) || "[]");
            if (Array.isArray(saved) && saved.length > 0) {
                aiHistory = saved;
                saved.forEach(function (turn) {
                    appendAiBubble(turn.role === "user" ? "user" : "ai", turn.content, false);
                });
                renderAiSuggestions([
                    "Quy trình thuê thiết bị như thế nào?",
                    "Chính sách đặt cọc 30% + CCCD là gì?",
                    "Xem bảng giá thiết bị nổi bật"
                ]);
                return;
            }
        } catch { }

        appendAiBubble("ai", "Xin chào! Mình là **Trợ lý AI TechRental**.\nBạn có thể hỏi nhanh về **giá thuê sản phẩm, phụ kiện kèm theo, cách thuê, đặt cọc 30% + CCCD, ưu đãi dài ngày** hoặc **kiểm tra đơn thuê**!", false);
        renderAiSuggestions([
            "Quy trình thuê thiết bị như thế nào?",
            "Chính sách đặt cọc 30% + CCCD là gì?",
            "Xem bảng giá thiết bị nổi bật",
            "Ưu đãi thuê dài ngày & mã giảm giá"
        ]);
    }

    async function sendAiQuestion(questionText) {
        const text = (questionText || "").trim();
        if (!text) return;

        appendAiBubble("user", text, true);
        aiInput.value = "";
        aiInput.disabled = true;
        aiSendBtn.disabled = true;

        const typingEl = document.createElement("div");
        typingEl.className = "tr-chat-bubble from-ai tr-typing";
        typingEl.innerHTML = '<div class="tr-bubble-author">Trợ lý AI TechRental</div><div class="tr-bubble-text">Đang tra cứu thông tin...</div>';
        aiMessagesEl.appendChild(typingEl);
        aiMessagesEl.scrollTop = aiMessagesEl.scrollHeight;

        try {
            const res = await fetch("/api/chat/ai", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({ message: text, history: aiHistory.slice(-8) })
            });
            typingEl.remove();
            if (!res.ok) {
                appendAiBubble("ai", "Xin lỗi, hiện mình chưa kết nối được dữ liệu. Bạn thử lại sau vài giây nhé.", false);
                return;
            }
            const data = await res.json();
            appendAiBubble("ai", data.reply || "Mình chưa có thông tin câu hỏi này, bạn có thể chuyển sang Chat với nhân viên nhé!", true);
            if (Array.isArray(data.suggestions)) renderAiSuggestions(data.suggestions);
        } catch {
            typingEl.remove();
            appendAiBubble("ai", "Kết nối bị gián đoạn. Vui lòng thử lại hoặc chuyển sang Chat với nhân viên.", false);
        } finally {
            aiInput.disabled = false;
            aiSendBtn.disabled = false;
            aiInput.focus();
        }
    }

    function setUnreadIndicators(hasUnread) {
        if (fabUnread) fabUnread.classList.toggle("d-none", !hasUnread);
        if (staffTabUnread) staffTabUnread.classList.toggle("d-none", !hasUnread);
    }

    function appendStaffMessage(msg) {
        if (!msg) return;
        if (staffMessagesEl.querySelector('[data-staff-msg-id="' + msg.id + '"]')) return;

        const emptyNote = staffMessagesEl.querySelector(".tr-staff-welcome");
        if (emptyNote) emptyNote.remove();

        const bubble = document.createElement("div");
        bubble.className = "tr-chat-bubble " + (msg.isFromStaff ? "from-staff" : "from-user");
        bubble.dataset.staffMsgId = msg.id;
        const authorName = msg.isFromStaff ? "Nhân viên" : msg.senderName;
        bubble.innerHTML = '<div class="tr-bubble-author">' + escapeHtml(authorName) + " · <span>" + escapeHtml(msg.sentAtDisplay) + '</span></div><div class="tr-bubble-text">' + escapeHtml(msg.content).replace(/\n/g, "<br>") + "</div>";
        staffMessagesEl.appendChild(bubble);
        staffMessagesEl.scrollTop = staffMessagesEl.scrollHeight;
    }

    function ensureStaffWelcomeIfEmpty() {
        if (staffMessagesEl.children.length > 0) return;
        const welcome = document.createElement("div");
        welcome.className = "tr-chat-bubble from-staff tr-staff-welcome";
        welcome.innerHTML = '<div class="tr-bubble-author">Đội ngũ tư vấn TechRental</div><div class="tr-bubble-text">Chào bạn! Hãy để lại câu hỏi chi tiết về combo thiết bị, lịch quay hoặc yêu cầu đặc biệt — nhân viên sẽ hỗ trợ rõ ràng, chuyên sâu cho bạn.</div>';
        staffMessagesEl.appendChild(welcome);
    }

    async function joinHubConversation() {
        if (!staffConversationId || !window.signalR) return;
        if (!hubConnection) {
            hubConnection = new signalR.HubConnectionBuilder()
                .withUrl("/hubs/support-chat")
                .withAutomaticReconnect()
                .build();
            hubConnection.on("ReceiveMessage", function (msg) {
                if (!msg || Number(msg.conversationId) !== Number(staffConversationId)) return;
                appendStaffMessage(msg);
                if (msg.isFromStaff && (!isOpen || currentMode !== "staff")) {
                    setUnreadIndicators(true);
                } else if (isOpen && currentMode === "staff" && msg.isFromStaff) {
                    fetch("/api/chat/staff/session?markRead=true").catch(function () { });
                }
            });
            try {
                await hubConnection.start();
            } catch {
                return;
            }
        }
        try {
            if (hubConnection.state === signalR.HubConnectionState.Connected) {
                await hubConnection.invoke("JoinConversation", staffConversationId, null);
            }
        } catch { }
    }

    function syncStaffUiState() {
        if (staffSessionBar) staffSessionBar.classList.toggle("d-none", !staffHasConversation);
        staffGuestFields.classList.toggle("d-none", isAuthenticatedCustomer || staffHasConversation);
    }

    async function loadStaffSession(markRead) {
        try {
            const res = await fetch("/api/chat/staff/session?markRead=" + (markRead ? "true" : "false"));
            if (!res.ok) return;
            const data = await res.json();
            staffHasConversation = !!data.hasConversation;
            staffConversationId = data.conversationId || null;

            syncStaffUiState();
            if (Array.isArray(data.messages) && data.messages.length > 0) {
                data.messages.forEach(appendStaffMessage);
            } else {
                ensureStaffWelcomeIfEmpty();
            }

            if (markRead) {
                setUnreadIndicators(false);
            } else {
                setUnreadIndicators(!!data.hasUnread);
            }

            if (staffConversationId) {
                joinHubConversation();
            }
        } catch { }
    }

    function setMode(mode) {
        currentMode = mode;
        const isAi = mode === "ai";
        modeAiBtn.classList.toggle("active", isAi);
        modeAiBtn.setAttribute("aria-selected", isAi ? "true" : "false");
        modeStaffBtn.classList.toggle("active", !isAi);
        modeStaffBtn.setAttribute("aria-selected", !isAi ? "true" : "false");

        aiPane.classList.toggle("d-none", !isAi);
        staffPane.classList.toggle("d-none", isAi);
        statusSub.textContent = isAi ? "Trợ lý AI · Trả lời ngay 24/7" : "Nhân viên tư vấn · Hỗ trợ chuyên sâu";

        if (!isAi) {
            loadStaffSession(true);
            if (!pollTimerId) {
                pollTimerId = window.setInterval(function () {
                    if (isOpen && currentMode === "staff") {
                        loadStaffSession(true);
                    } else if (staffHasConversation) {
                        loadStaffSession(false);
                    }
                }, 4000);
            }
            staffInput.focus();
        } else {
            aiInput.focus();
        }
    }

    function toggleOpen(open) {
        isOpen = open;
        panel.classList.toggle("d-none", !isOpen);
        fab.setAttribute("aria-expanded", isOpen ? "true" : "false");
        if (isOpen) {
            if (currentMode === "staff") loadStaffSession(true);
            else aiInput.focus();
        }
    }

    fab.addEventListener("click", function () { toggleOpen(!isOpen); });
    closeBtn.addEventListener("click", function () { toggleOpen(false); });
    modeAiBtn.addEventListener("click", function () { setMode("ai"); });
    modeStaffBtn.addEventListener("click", function () { setMode("staff"); });
    switchToStaffLink.addEventListener("click", function () { setMode("staff"); });

    if (staffLeaveBtn) {
        staffLeaveBtn.addEventListener("click", async function () {
            staffLeaveBtn.disabled = true;
            staffError.classList.add("d-none");
            try {
                await fetch("/api/chat/staff/leave", { method: "POST" });
            } catch { }
            if (hubConnection) {
                try {
                    await hubConnection.stop();
                } catch { }
                hubConnection = null;
            }
            staffHasConversation = false;
            staffConversationId = null;
            setUnreadIndicators(false);
            staffMessagesEl.innerHTML = "";
            ensureStaffWelcomeIfEmpty();
            staffInput.value = "";
            if (!isAuthenticatedCustomer) {
                if (staffGuestName) staffGuestName.value = "";
                if (staffGuestEmail) staffGuestEmail.value = "";
            }
            syncStaffUiState();
            staffLeaveBtn.disabled = false;
            if (staffGuestFields && !staffGuestFields.classList.contains("d-none") && staffGuestName) {
                staffGuestName.focus();
            } else {
                staffInput.focus();
            }
        });
    }

    aiForm.addEventListener("submit", function (e) {
        e.preventDefault();
        sendAiQuestion(aiInput.value);
    });

    staffForm.addEventListener("submit", async function (e) {
        e.preventDefault();
        staffError.classList.add("d-none");
        const content = staffInput.value.trim();
        if (!content) return;

        const needGuestName = !isAuthenticatedCustomer && !staffHasConversation;
        const guestNameVal = staffGuestName ? staffGuestName.value.trim() : "";
        if (needGuestName && !guestNameVal) {
            staffError.textContent = "Vui lòng nhập tên của bạn trước khi gửi cho nhân viên.";
            staffError.classList.remove("d-none");
            staffGuestName.focus();
            return;
        }

        staffInput.disabled = true;
        try {
            const res = await fetch("/api/chat/staff/send", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify({
                    content: content,
                    guestName: guestNameVal || null,
                    guestEmail: staffGuestEmail ? (staffGuestEmail.value.trim() || null) : null
                })
            });
            const data = await res.json();
            if (!res.ok) {
                staffError.textContent = data.message || "Không gửi được tin nhắn.";
                staffError.classList.remove("d-none");
                return;
            }
            staffInput.value = "";
            staffHasConversation = true;
            staffConversationId = data.conversationId;
            syncStaffUiState();
            appendStaffMessage(data.message);
            joinHubConversation();
        } catch {
            staffError.textContent = "Mất kết nối máy chủ, vui lòng thử lại.";
            staffError.classList.remove("d-none");
        } finally {
            staffInput.disabled = false;
            staffInput.focus();
        }
    });

    initAiGreeting();
    loadStaffSession(false);
})();
