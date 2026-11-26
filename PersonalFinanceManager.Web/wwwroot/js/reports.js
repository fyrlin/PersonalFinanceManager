// Reports page: draws the three charts with Chart.js (D-81, D-85, D-86).
// Each chart's numbers come from the server as JSON in a <script type="application/json"> block;
// the table next to each chart shows the same numbers, so a chart is an extra, not the only source.

(function () {
    if (typeof Chart === 'undefined') return;

    // No animation for people who asked their system for less motion
    var reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    var animation = reduceMotion ? false : { duration: 300 };

    // Axis numbers in the page's language: 1,000 in English (1 000 in Bulgarian later)
    var numberFormat = new Intl.NumberFormat(document.documentElement.lang || 'en', { maximumFractionDigits: 0 });

    var ink = '#10231C', muted = '#4A5B53', grid = '#E1EAE4';
    Chart.defaults.font.family = "'Inter', system-ui, sans-serif";
    Chart.defaults.color = muted;

    var tooltip = { backgroundColor: ink, padding: 10, titleFont: { weight: '700' } };

    function readData(id) {
        var source = document.getElementById(id);
        return source ? JSON.parse(source.textContent) : null;
    }

    // ---------- Expenses by category: doughnut ----------
    (function () {
        var canvas = document.getElementById('expense-chart');
        var data = readData('expense-chart-data');
        if (!canvas || !data) return;

        new Chart(canvas, {
            type: 'doughnut',
            data: {
                labels: data.labels,
                datasets: [{
                    data: data.values,
                    backgroundColor: data.colors,
                    borderColor: '#ffffff',   // a 2px white gap between slices
                    borderWidth: 2,
                    hoverOffset: 6
                }]
            },
            options: {
                cutout: '66%',              // ring thickness as in the design's Reports board
                animation: animation,
                plugins: {
                    legend: { display: false },   // the table is the legend
                    tooltip: Object.assign({}, tooltip, {
                        callbacks: {
                            // "Food: 412.60 € · 22.5%", formatted by the server like the table
                            label: function (ctx) { return ' ' + ctx.label + ': ' + data.tooltips[ctx.dataIndex]; }
                        }
                    })
                }
            }
        });
    })();

    // ---------- Income vs. expenses: grouped bars ----------
    (function () {
        var canvas = document.getElementById('monthly-chart');
        var data = readData('monthly-chart-data');
        if (!canvas || !data) return;

        // The design's striped fill for expenses: light diagonal lines on red. Without the
        // stripes, red and green look alike to red-blind people (D-86)
        function stripes(base, stripe) {
            var tile = document.createElement('canvas');
            tile.width = tile.height = 8;
            var c = tile.getContext('2d');
            c.fillStyle = base;
            c.fillRect(0, 0, 8, 8);
            c.strokeStyle = stripe;
            c.lineWidth = 2.4;
            c.beginPath();
            // 45° lines, drawn across the tile edges so they join up seamlessly
            c.moveTo(-2, 2); c.lineTo(2, -2);
            c.moveTo(0, 8); c.lineTo(8, 0);
            c.moveTo(6, 10); c.lineTo(10, 6);
            c.stroke();
            return c.createPattern(tile, 'repeat');
        }

        new Chart(canvas, {
            type: 'bar',
            data: {
                labels: data.labels,
                datasets: [
                    { label: data.incomeLabel, data: data.income, backgroundColor: data.incomeColor, texts: data.incomeText },
                    { label: data.expensesLabel, data: data.expenses, backgroundColor: stripes(data.expenseColor, data.expenseStripeColor), texts: data.expensesText }
                ]
            },
            options: {
                maintainAspectRatio: false,
                animation: animation,
                datasets: { bar: { borderRadius: 4, categoryPercentage: 0.6, barPercentage: 0.9, maxBarThickness: 40 } },   // a small gap between the pair; not too wide with few months
                interaction: { mode: 'index', intersect: false },   // hovering a month shows both bars
                scales: {
                    x: { grid: { display: false }, border: { color: grid }, ticks: { color: ink, font: { weight: '600' } } },
                    y: {
                        beginAtZero: true,   // bars always start at 0
                        grid: { color: grid }, border: { display: false },
                        ticks: { maxTicksLimit: 5, callback: function (v) { return numberFormat.format(v); } }
                    }
                },
                plugins: {
                    legend: { display: false },   // the HTML legend above the chart, with the striped swatch
                    tooltip: Object.assign({}, tooltip, {
                        callbacks: {
                            title: function (items) { return data.titles[items[0].dataIndex]; },
                            label: function (ctx) { return ' ' + ctx.dataset.label + ': ' + ctx.dataset.texts[ctx.dataIndex]; }
                        }
                    })
                }
            }
        });
    })();

    // ---------- Balance over time: line ----------
    (function () {
        var canvas = document.getElementById('balance-chart');
        var data = readData('balance-chart-data');
        if (!canvas || !data) return;

        var last = data.values.length - 1;

        // A thin vertical line under the mouse, so it's clear which month the tooltip belongs to
        var crosshair = {
            id: 'crosshair',
            afterDatasetsDraw: function (chart) {
                var active = chart.tooltip && chart.tooltip.getActiveElements();
                if (!active || !active.length) return;
                var x = active[0].element.x, area = chart.chartArea, c = chart.ctx;
                c.save();
                c.strokeStyle = '#9DB0A6';
                c.lineWidth = 1;
                c.beginPath(); c.moveTo(x, area.top); c.lineTo(x, area.bottom); c.stroke();
                c.restore();
            }
        };

        // The design writes the latest balance next to the last point
        var lastLabel = {
            id: 'lastLabel',
            afterDatasetsDraw: function (chart) {
                var point = chart.getDatasetMeta(0).data[last];
                if (!point) return;
                var c = chart.ctx;
                c.save();
                var text = data.texts[last];
                c.font = "800 12px 'Inter', system-ui, sans-serif";
                c.fillStyle = ink;
                c.textBaseline = 'bottom';
                // Left of the point, unless that would run past the chart's left edge
                var fitsLeft = point.x - 6 - c.measureText(text).width >= chart.chartArea.left;
                c.textAlign = fitsLeft ? 'right' : 'left';
                c.fillText(text, fitsLeft ? point.x - 6 : point.x + 6, point.y - 10);
                c.restore();
            }
        };

        new Chart(canvas, {
            type: 'line',
            data: {
                labels: data.labels,
                datasets: [{
                    data: data.values,
                    borderColor: '#0B6E4F',
                    borderWidth: 3,
                    fill: true,
                    backgroundColor: '#EAF7F0',
                    tension: 0,
                    // White dots with a green ring; the last one bigger and lime, as in the design
                    pointBackgroundColor: data.values.map(function (_, i) { return i === last ? '#7AC943' : '#ffffff'; }),
                    pointBorderColor: '#0B6E4F',
                    pointBorderWidth: 2.5,
                    pointRadius: data.values.map(function (_, i) { return i === last ? 7 : 4.5; }),
                    pointHoverRadius: 7
                }]
            },
            options: {
                maintainAspectRatio: false,
                animation: animation,
                layout: { padding: { top: 24, right: 8 } },   // room for the last point's label
                interaction: { mode: 'index', intersect: false },
                scales: {
                    // offset: each month gets a slot with its point in the middle, so a single month isn't stuck to the edge
                    x: { offset: true, grid: { display: false }, border: { color: grid }, ticks: { color: ink, font: { weight: '600' } } },
                    y: {
                        grid: { color: grid }, border: { display: false },
                        ticks: { maxTicksLimit: 5, callback: function (v) { return numberFormat.format(v); } }
                    }
                },
                plugins: {
                    legend: { display: false },   // one line: the card's title names it
                    tooltip: Object.assign({}, tooltip, {
                        displayColors: false,
                        callbacks: {
                            title: function (items) { return data.titles[items[0].dataIndex]; },
                            label: function (ctx) { return data.texts[ctx.dataIndex]; }
                        }
                    })
                }
            },
            plugins: [crosshair, lastLabel]
        });
    })();
})();
