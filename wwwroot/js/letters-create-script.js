(() => {
    const usersEl = document.getElementById('letterUsersData');
    const cfgEl = document.getElementById('letterReplyConfig');
    window.usersList = usersEl ? JSON.parse(usersEl.textContent) : [];
    let replyConfig = cfgEl ? JSON.parse(cfgEl.textContent) : {};
    window.letterReplyConfig = {
        isReplyMode: !!replyConfig.isReplyMode,
        replyToLetterId: replyConfig.replyToLetterId ?? null,
        defaultSubject: replyConfig.defaultSubject ?? '',
        defaultReceiverId: replyConfig.defaultReceiverId ?? ''
    };

    // ─── Segmented radio picker wiring (Priority / Confidentiality) ───
    document.querySelectorAll('.lts-picker input[type="radio"]').forEach(radio => {
        radio.addEventListener('change', function () {
            const container = this.closest('.lts-picker');
            container.querySelectorAll('.lts-picker-opt').forEach(lbl => {
                lbl.classList.remove('active');
            });
            const activeLabel = this.closest('.lts-picker-opt');
            if (activeLabel) activeLabel.classList.add('active');
        });
    });
})();
