document.addEventListener('DOMContentLoaded', function () {
    const editModal = document.getElementById('editOfferingModal');
    if (editModal && !editModal.dataset.bound) {
        editModal.dataset.bound = '1';
        editModal.addEventListener('show.bs.modal', function (event) {
            const button = event.relatedTarget;
            if (!button) return;
            document.getElementById('editOfferingId').value = button.getAttribute('data-id') || '';
            document.getElementById('editDepartment').value = button.getAttribute('data-department') || '';
            document.getElementById('editAcademicYear').value = button.getAttribute('data-academicyear') || '';
            document.getElementById('editSemester').value = button.getAttribute('data-semester') || '';
            document.getElementById('editModalTitle').textContent = 'Offering Info';
        });
    }

    const deleteModal = document.getElementById('deleteOfferingModal');
    if (deleteModal && !deleteModal.dataset.bound) {
        deleteModal.dataset.bound = '1';
        deleteModal.addEventListener('show.bs.modal', function (event) {
            const button = event.relatedTarget;
            if (!button) return;
            document.getElementById('deleteOfferingId').value = button.getAttribute('data-id') || '';
        });
    }
});
