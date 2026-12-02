document.addEventListener('DOMContentLoaded', function () {
    const editCourseModal = document.getElementById('editCourseModal');
    if (editCourseModal) {
        editCourseModal.addEventListener('show.bs.modal', function (event) {
            const button = event.relatedTarget;
            if (!button) return;
            document.getElementById('editCourseId').value = button.getAttribute('data-id');
            document.getElementById('editCourseCode').value = button.getAttribute('data-code');
            document.getElementById('editCourseName').value = button.getAttribute('data-name');
            document.getElementById('editCourseCredits').value = button.getAttribute('data-credits');
            document.getElementById('editCourseLecture').value = button.getAttribute('data-lecture');
            document.getElementById('editCourseLab').value = 0;
        });
    }

    const editRoomModal = document.getElementById('editRoomModal');
    if (editRoomModal) {
        editRoomModal.addEventListener('show.bs.modal', function (event) {
            const button = event.relatedTarget;
            if (!button) return;
            document.getElementById('editRoomId').value = button.getAttribute('data-id');
            document.getElementById('editRoomName').value = button.getAttribute('data-name');
            document.getElementById('editRoomCapacity').value = button.getAttribute('data-capacity');
            document.getElementById('editRoomType').value = button.getAttribute('data-type');
        });
    }

    const editTypeModal = document.getElementById('editTypeModal');
    if (editTypeModal) {
        editTypeModal.addEventListener('show.bs.modal', function (event) {
            const button = event.relatedTarget;
            if (!button) return;
            document.getElementById('editTypeId').value = button.getAttribute('data-id');
            document.getElementById('editTypeName').value = button.getAttribute('data-name');
            document.getElementById('editTypeDesc').value = button.getAttribute('data-description');
        });
    }
});
