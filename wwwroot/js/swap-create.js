(function () {
    const modeMove = document.getElementById('modeMove');
    const modeSwap = document.getElementById('modeSwap');
    const peerWrap = document.getElementById('peerMeetingWrap');
    const dayEl = document.getElementById('targetDay');
    const slotEl = document.getElementById('targetSlot');

    function sync() {
        const isSwap = modeSwap && modeSwap.checked;
        if (peerWrap) peerWrap.style.display = isSwap ? '' : 'none';
        if (dayEl) dayEl.disabled = isSwap;
        if (slotEl) slotEl.disabled = isSwap;
    }

    if (modeMove) modeMove.addEventListener('change', sync);
    if (modeSwap) modeSwap.addEventListener('change', sync);
    sync();
})();
