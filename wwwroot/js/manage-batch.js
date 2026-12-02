(function () {
    let courseHoursMap = {};

    document.addEventListener('DOMContentLoaded', function () {
        const hoursEl = document.getElementById('manageBatchCourseHours');
        if (hoursEl) {
            try { courseHoursMap = JSON.parse(hoursEl.textContent || '{}'); } catch { courseHoursMap = {}; }
        }

        const courseSelect = document.getElementById('courseId');
        if (courseSelect) {
            courseSelect.addEventListener('change', function () {
                document.getElementById('contactHours').value = courseHoursMap[this.value] ?? '';
            });
        }

        document.querySelectorAll('.rt-check').forEach(ch => {
            ch.addEventListener('change', (e) => {
                const id = e.target.value;
                const hrs = document.querySelector('.rt-hours[data-rt="' + id + '"]');
                if (hrs) hrs.style.display = e.target.checked ? 'block' : 'none';
            });
        });
    });

    window.submitAddToBatch = function () {
        const form = document.getElementById('addCourseForm');
        const postUrl = form ? form.dataset.addUrl : '';
        const batchId = parseInt(document.getElementById('batchId').value);
        const courseId = parseInt(document.getElementById('courseId').value);
        const instructorId = document.getElementById('instructorId').value || null;
        const roomTypeIds = [];
        const hours = {};

        document.querySelectorAll('.rt-check:checked').forEach(cb => {
            const id = parseInt(cb.value);
            roomTypeIds.push(id);
            const h = document.querySelector('.rt-hours[data-rt="' + id + '"]').value || 0;
            hours[id] = parseInt(h);
        });

        if (!courseId) { alert('Select course'); return; }

        fetch(postUrl, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]')?.value || ''
            },
            body: JSON.stringify({ BatchId: batchId, CourseId: courseId, InstructorId: instructorId, RoomTypeIds: roomTypeIds, HoursPerRoomType: hours })
        }).then(r => r.json()).then(j => {
            if (j.success) location.reload();
            else alert('Error: ' + (j.error || j.message || 'unknown'));
        }).catch(e => alert('Error: ' + e));
    };
})();
