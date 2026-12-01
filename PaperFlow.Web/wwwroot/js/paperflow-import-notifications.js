(() => {
    'use strict';
    if (!window.signalR) return;
    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/paper-import')
        .withAutomaticReconnect()
        .build();
    connection.on('PaperImported', (count) => {
        if (!Number.isInteger(count) || count < 1) return;
        const alert = document.createElement('div');
        alert.setAttribute('role', 'status');
        alert.className = 'alert alert-success shadow position-fixed bottom-0 end-0 m-3';
        alert.style.zIndex = '1080';
        alert.textContent = count === 1 ? 'Paper saved to your library.' : `${count} papers saved to your library.`;
        document.body.appendChild(alert);
        window.setTimeout(() => alert.remove(), 5000);
    });
    connection.start().catch(err => console.warn('PaperFlow realtime unavailable', err));
})();

