(function () {
    const STORAGE_KEY = 'csmsDemoGuideChecklist';

    function loadState() {
        try {
            return JSON.parse(localStorage.getItem(STORAGE_KEY) || '{}');
        } catch {
            return {};
        }
    }

    function saveState(state) {
        localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
    }

    function updateProgress() {
        const checks = document.querySelectorAll('.guide-step-check');
        let done = 0;
        checks.forEach(cb => {
            const card = document.querySelector(`[data-step-id="${cb.dataset.step}"]`);
            if (cb.checked) {
                done++;
                if (card) card.classList.add('step-completed');
            } else {
                if (card) card.classList.remove('step-completed');
            }
        });

        const total = checks.length;
        const pct = total === 0 ? 0 : Math.round((done / total) * 100);
        const bar = document.getElementById('guideProgressBar');
        const txt = document.getElementById('guideProgressText');
        if (bar) {
            bar.style.width = pct + '%';
            bar.setAttribute('aria-valuenow', pct);
        }
        if (txt) {
            txt.innerText = `${done} / ${total} steps`;
        }
    }

    document.addEventListener('DOMContentLoaded', function () {
        const state = loadState();
        const checks = document.querySelectorAll('.guide-step-check');
        checks.forEach(cb => {
            cb.checked = !!state[cb.dataset.step];
            cb.addEventListener('change', function () {
                const next = loadState();
                next[cb.dataset.step] = cb.checked;
                saveState(next);
                updateProgress();
            });
        });

        const resetBtn = document.getElementById('btnResetGuideChecklist');
        if (resetBtn) {
            resetBtn.addEventListener('click', function () {
                localStorage.removeItem(STORAGE_KEY);
                checks.forEach(cb => { cb.checked = false; });
                updateProgress();
            });
        }

        updateProgress();
    });
})();
