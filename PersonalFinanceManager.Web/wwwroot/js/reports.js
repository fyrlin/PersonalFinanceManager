// Reports page: draws the "Expenses by category" doughnut with Chart.js (D-81).
// The numbers come from the server as JSON in <script id="expense-chart-data">; the table
// next to the chart shows the same numbers, so the chart is an extra, not the only source.

(function () {
    var canvas = document.getElementById('expense-chart');
    var source = document.getElementById('expense-chart-data');
    if (!canvas || !source || typeof Chart === 'undefined') return;

    var data = JSON.parse(source.textContent);

    // No animation for people who asked their system for less motion
    var reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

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
            responsive: true,
            maintainAspectRatio: true,
            animation: reduceMotion ? false : { duration: 300 },
            plugins: {
                legend: { display: false },   // the table is the legend
                tooltip: {
                    backgroundColor: '#10231C',
                    padding: 10,
                    displayColors: true,
                    callbacks: {
                        // "Food: 412.60 € · 22.5%", formatted by the server like the table
                        label: function (ctx) { return ' ' + ctx.label + ': ' + data.tooltips[ctx.dataIndex]; }
                    }
                }
            }
        }
    });
})();
