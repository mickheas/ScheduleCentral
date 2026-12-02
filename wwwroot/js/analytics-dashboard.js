(function () {
    document.addEventListener('DOMContentLoaded', function () {
        const configEl = document.getElementById('analyticsChartsConfig');
        if (!configEl || typeof Chart === 'undefined') return;

        let charts = [];
        try {
            charts = JSON.parse(configEl.textContent || '[]');
        } catch {
            return;
        }

        Chart.defaults.font.family = '-apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif';
        Chart.defaults.font.size = 11;
        Chart.defaults.color = '#64748b';
        Chart.defaults.plugins.tooltip.padding = 10;
        Chart.defaults.plugins.tooltip.cornerRadius = 8;
        Chart.defaults.plugins.tooltip.backgroundColor = 'rgba(15, 23, 42, 0.9)';

        const defaultPalette = ['#6366f1', '#10b981', '#f59e0b', '#06b6d4', '#ec4899', '#8b5cf6', '#ef4444'];

        function getGradient(ctx, colorStart, colorEnd) {
            const gradient = ctx.createLinearGradient(0, 0, 0, 300);
            gradient.addColorStop(0, colorStart);
            gradient.addColorStop(1, colorEnd);
            return gradient;
        }

        function renderEmptyNotice(canvasId, message) {
            const canvas = document.getElementById(canvasId);
            if (!canvas || !canvas.parentElement) return;
            canvas.style.display = 'none';
            const notice = document.createElement('div');
            notice.className = 'h-100 d-flex align-items-center justify-content-center text-muted small text-center px-3';
            notice.innerText = message || 'No data available.';
            canvas.parentElement.appendChild(notice);
        }

        function renderDoughnut(cfg) {
            const total = (cfg.data || []).reduce((acc, v) => acc + v, 0);
            if (!cfg.labels || cfg.labels.length === 0 || total === 0) {
                renderEmptyNotice(cfg.canvasId, cfg.emptyMessage);
                return;
            }
            const canvas = document.getElementById(cfg.canvasId);
            if (!canvas) return;
            new Chart(canvas.getContext('2d'), {
                type: 'doughnut',
                data: {
                    labels: cfg.labels,
                    datasets: [{
                        data: cfg.data,
                        backgroundColor: cfg.colors && cfg.colors.length ? cfg.colors : defaultPalette,
                        borderWidth: 0,
                        hoverOffset: 4
                    }]
                },
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    cutout: '70%',
                    plugins: {
                        legend: { position: 'right', labels: { boxWidth: 10, usePointStyle: true } }
                    }
                }
            });
        }

        function renderBar(cfg) {
            if (!cfg.labels || cfg.labels.length === 0) {
                renderEmptyNotice(cfg.canvasId, cfg.emptyMessage);
                return;
            }
            const canvas = document.getElementById(cfg.canvasId);
            if (!canvas) return;
            const ctx = canvas.getContext('2d');
            new Chart(ctx, {
                type: 'bar',
                data: {
                    labels: cfg.labels,
                    datasets: [{
                        label: cfg.seriesLabel || 'Value',
                        data: cfg.data,
                        backgroundColor: getGradient(ctx, cfg.colorStart || '#818cf8', cfg.colorEnd || '#4f46e5'),
                        borderRadius: 6,
                        barPercentage: 0.55
                    }]
                },
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    plugins: { legend: { display: false } },
                    scales: {
                        x: { grid: { display: false } },
                        y: { beginAtZero: true, border: { display: false }, grid: { color: '#f1f5f9', borderDash: [5, 5] } }
                    }
                }
            });
        }

        function renderLine(cfg) {
            if (!cfg.labels || cfg.labels.length === 0) {
                renderEmptyNotice(cfg.canvasId, cfg.emptyMessage);
                return;
            }
            const canvas = document.getElementById(cfg.canvasId);
            if (!canvas) return;
            const ctx = canvas.getContext('2d');
            const fillGrad = ctx.createLinearGradient(0, 0, 0, 200);
            fillGrad.addColorStop(0, 'rgba(6, 182, 212, 0.25)');
            fillGrad.addColorStop(1, 'rgba(6, 182, 212, 0.0)');
            new Chart(ctx, {
                type: 'line',
                data: {
                    labels: cfg.labels,
                    datasets: [{
                        label: cfg.seriesLabel || 'Count',
                        data: cfg.data,
                        borderColor: '#06b6d4',
                        backgroundColor: fillGrad,
                        fill: true,
                        tension: 0.35,
                        pointRadius: 3,
                        pointHoverRadius: 5
                    }]
                },
                options: {
                    responsive: true,
                    maintainAspectRatio: false,
                    plugins: { legend: { display: false } },
                    scales: {
                        x: { grid: { display: false } },
                        y: { beginAtZero: true, border: { display: false }, grid: { color: '#f1f5f9' } }
                    }
                }
            });
        }

        charts.forEach(function (cfg) {
            if (cfg.type === 'doughnut') renderDoughnut(cfg);
            else if (cfg.type === 'line') renderLine(cfg);
            else renderBar(cfg);
        });
    });
})();
