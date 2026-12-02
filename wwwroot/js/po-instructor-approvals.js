(function () {
    const modal = document.getElementById('approvalModal');
    if (!modal) return;

    modal.addEventListener('show.bs.modal', function (event) {
        const btn = event.relatedTarget;
        if (!btn) return;

        const id = btn.getAttribute('data-id') || '';
        const name = btn.getAttribute('data-name') || '';
        const email = btn.getAttribute('data-email') || '';
        const dept = btn.getAttribute('data-department') || '-';
        const hours = btn.getAttribute('data-hours') || '';
        const registered = btn.getAttribute('data-registered') || '-';

        document.getElementById('apprName').innerText = name;
        document.getElementById('apprEmail').innerText = email;
        document.getElementById('apprDept').innerText = (dept && dept.trim().length) ? dept : '-';
        document.getElementById('apprHours').innerText = hours ? `${hours} hours` : '-';
        document.getElementById('apprRegistered').innerText = registered;

        document.getElementById('approveInstructorId').value = id;
        document.getElementById('rejectInstructorId').value = id;
    });
})();
