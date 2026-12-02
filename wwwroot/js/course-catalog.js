document.addEventListener('DOMContentLoaded', function () {
    const editModal = document.getElementById('editCourseModal');
    if (!editModal) return;

    editModal.addEventListener('show.bs.modal', function (event) {
        const btn = event.relatedTarget;
        if (!btn) return;
        document.getElementById('editCourseId').value = btn.getAttribute('data-id');
        document.getElementById('editCourseCode').value = btn.getAttribute('data-code');
        document.getElementById('editCourseName').value = btn.getAttribute('data-name');
        document.getElementById('editCourseCredits').value = btn.getAttribute('data-credits');
        document.getElementById('editCourseLecture').value = btn.getAttribute('data-lecture');
        document.getElementById('editCourseLab').value = 0;
    });
});
