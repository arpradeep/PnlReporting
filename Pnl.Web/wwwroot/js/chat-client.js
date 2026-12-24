(() => {
    const root = document.querySelector(".chat-layout");
    if (!root || !window.signalR) return;
    const usersUrl = root.dataset.usersUrl, historyUrl = root.dataset.historyUrl;
    const list = document.getElementById("userList"), messages = document.getElementById("messageList");
    const state = document.getElementById("connectionState"), who = document.getElementById("chatWith");
    const presence = document.getElementById("presenceState"), typing = document.getElementById("typingState");
    const input = document.getElementById("messageText"), send = document.getElementById("sendButton");
    const error = document.getElementById("chatError"), online = new Set();
    let selected = null, typingTimeout;
    const connection = new signalR.HubConnectionBuilder().withUrl("/hubs/chat", { accessTokenFactory: () => window.chatRequestToken || "" }).withAutomaticReconnect().build();
    const setState = (text, ok) => { state.textContent = text; state.classList.toggle("connected", ok); };
    const showError = text => { error.textContent = text || ""; };
    const time = value => new Date(value).toLocaleString([], { dateStyle: "short", timeStyle: "short" });

    function userButton(user) {
        const button = document.createElement("button"); button.type = "button";
        button.className = "chat-user" + (selected?.id === user.id ? " active" : ""); button.dataset.userId = user.id;
        const dot = document.createElement("span"); dot.className = "presence-dot" + (user.online ? " online" : "");
        const identity = document.createElement("span"); identity.className = "chat-user-identity";
        const name = document.createElement("strong"); name.textContent = user.name || user.email || "User";
        const email = document.createElement("small"); email.textContent = user.email || ""; identity.append(name, email);
        button.append(dot, identity);
        if (user.unread) { const badge = document.createElement("span"); badge.className = "unread-badge"; badge.textContent = user.unread; button.append(badge); }
        button.addEventListener("click", () => selectUser(user)); return button;
    }
    async function loadUsers() {
        const response = await fetch(usersUrl, { credentials: "same-origin" });
        if (!response.ok) throw new Error(`Could not load users (HTTP ${response.status}).`);
        const users = await response.json(); online.clear(); users.filter(x => x.online).forEach(x => online.add(x.id));
        list.replaceChildren();
        if (!users.length) { const p = document.createElement("p"); p.className = "chat-muted"; p.textContent = "No other registered users yet."; list.append(p); return; }
        users.forEach(user => list.append(userButton(user)));
        if (selected) { const fresh = users.find(x => x.id === selected.id); if (fresh) selected = fresh; }
    }
    function addMessage(message, mine) {
        messages.querySelector(".chat-empty")?.remove();
        const item = document.createElement("article"); item.className = "chat-message" + (mine ? " mine" : ""); item.dataset.messageId = message.id;
        const body = document.createElement("div"); body.className = "chat-message-body"; body.textContent = message.text;
        const meta = document.createElement("div"); meta.className = "chat-message-meta"; meta.textContent = time(message.sentAtUtc) + (mine && message.readAtUtc ? " · Read" : "");
        item.append(body, meta); messages.append(item); messages.scrollTop = messages.scrollHeight;
    }
    async function selectUser(user) {
        selected = user; who.textContent = user.name || user.email || "Chat";
        presence.textContent = online.has(user.id) ? "Online" : "Offline"; presence.classList.toggle("online-text", online.has(user.id));
        input.disabled = false; send.disabled = false; typing.textContent = ""; showError("");
        list.querySelectorAll(".chat-user").forEach(x => x.classList.toggle("active", x.dataset.userId === user.id));
        messages.replaceChildren();
        const response = await fetch(`${historyUrl}?userId=${encodeURIComponent(user.id)}`, { credentials: "same-origin" });
        if (!response.ok) { showError("Could not load chat history."); return; }
        const history = await response.json();
        if (!history.length) { const p = document.createElement("p"); p.className = "chat-empty"; p.textContent = "No messages yet. Start the conversation."; messages.append(p); }
        else history.forEach(message => addMessage(message, message.senderUserId !== user.id));
        user.unread = 0; await loadUsers();
    }

    connection.on("ReceivePrivate", message => {
        if (selected?.id === message.senderUserId) { addMessage(message, false); fetch(`${historyUrl}?userId=${encodeURIComponent(selected.id)}`, { credentials: "same-origin" }).catch(() => {}); }
        else loadUsers().catch(() => {});
    });
    connection.on("MessageSent", message => { if (selected?.id === message.recipientUserId) addMessage(message, true); });
    connection.on("PresenceChanged", (id, isOnline) => {
        if (isOnline) online.add(id); else online.delete(id);
        const dot = list.querySelector(`[data-user-id="${CSS.escape(id)}"] .presence-dot`); if (dot) dot.classList.toggle("online", isOnline);
        if (selected?.id === id) { presence.textContent = isOnline ? "Online" : "Offline"; presence.classList.toggle("online-text", isOnline); }
    });
    connection.on("TypingChanged", (id, active) => { if (selected?.id === id) typing.textContent = active ? "Typing…" : ""; });
    connection.on("MessagesRead", id => { if (selected?.id === id) messages.querySelectorAll(".chat-message.mine .chat-message-meta").forEach(x => { if (!x.textContent.includes("Read")) x.textContent += " · Read"; }); });
    connection.onreconnecting(() => setState("Reconnecting…", false)); connection.onreconnected(() => setState("Connected", true)); connection.onclose(() => setState("Disconnected", false));
    document.getElementById("messageForm").addEventListener("submit", async event => {
        event.preventDefault(); const text = input.value.trim(); if (!selected || !text) return;
        showError(""); send.disabled = true;
        try { await connection.invoke("SendPrivate", selected.id, text); input.value = ""; await connection.invoke("SetTyping", selected.id, false); }
        catch (e) { showError(e.message || "Message could not be sent."); }
        finally { send.disabled = !selected; }
    });
    input.addEventListener("input", () => {
        if (!selected || connection.state !== signalR.HubConnectionState.Connected) return;
        connection.invoke("SetTyping", selected.id, true).catch(() => {}); clearTimeout(typingTimeout);
        typingTimeout = setTimeout(() => connection.invoke("SetTyping", selected.id, false).catch(() => {}), 900);
    });
    (async () => {
        try {
            await loadUsers();
        } catch (e) {
            setState("Disconnected", false);
            showError(e.message || "Could not load chat users.");
            return;
        }

        try {
            await connection.start();
            setState("Connected", true);
        } catch {
            setState("Disconnected", false);
            showError("SignalR could not connect. Refresh the page to retry.");
        }
    })();
})();
