(function () {
    document.addEventListener('DOMContentLoaded', function () {
        const canvas = document.getElementById('offeringsStatusChart');
        const dataEl = document.getElementById('homeOfferingsChartData');
        if (!canvas || !dataEl || typeof Chart === 'undefined') return;

        let rawData = {};
        try {
            rawData = JSON.parse(dataEl.textContent || '{}');
        } catch {
            return;
        }

        const labels = Object.keys(rawData);
        const values = Object.values(rawData);
        if (labels.length === 0) return;

        const statusPalette = {
            Creation: '#94a3b8',
            Draft: '#9ca3af',
            Submitted: '#0ea5e9',
            InReview: '#6366f1',
            Approved: '#22c55e',
            Rejected: '#ef4444',
            Returned: '#f97316'
        };

        const fallbackColors = ['#4f46e5', '#0ea5e9', '#22c55e', '#f97316', '#ec4899', '#6366f1'];

        function hexToRgba(hex, alpha) {
            if (!hex) return 'rgba(0,0,0,0.5)';
            const r = parseInt(hex.slice(1, 3), 16);
            const g = parseInt(hex.slice(3, 5), 16);
            const b = parseInt(hex.slice(5, 7), 16);
            return `rgba(${r}, ${g}, ${b}, ${alpha})`;
        }

        const backgroundColors = labels.map((label, index) => {
            const hex = statusPalette[label] || fallbackColors[index % fallbackColors.length];
            return hexToRgba(hex, 0.6);
        });

        const borderColors = labels.map((label, index) => {
            return statusPalette[label] || fallbackColors[index % fallbackColors.length];
        });

        new Chart(canvas.getContext('2d'), {
            type: 'polarArea',
            data: {
                labels: labels,
                datasets: [{
                    data: values,
                    backgroundColor: backgroundColors,
                    borderColor: borderColors,
                    borderWidth: 1
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                scales: {
                    r: {
                        ticks: { display: false, backdropColor: 'transparent' },
                        grid: { color: '#e2e8f0' },
                        pointLabels: { display: true, centerPointLabels: true, font: { size: 11 } }
                    }
                },
                plugins: {
                    legend: {
                        display: true,
                        position: 'bottom',
                        labels: { usePointStyle: true, padding: 20, font: { size: 11 } }
                    },
                    tooltip: {
                        backgroundColor: '#0f172a',
                        padding: 12,
                        titleFont: { size: 13 },
                        bodyFont: { size: 12 },
                        cornerRadius: 8,
                        displayColors: true
                    }
                },
                layout: { padding: 10 }
            }
        });
    });
})();
