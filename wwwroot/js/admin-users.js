$(function () {
    const modal = $('#userModal');
    if (!modal.length) return;

    $('button[data-bs-toggle="modal"]').on('click', function () {
        const url = $(this).data('url');
        modal.find('.modal-content').html(`
            <div class="modal-body text-center p-5">
                <div class="spinner-border text-cyan" role="status"></div>
            </div>
        `);

        $.get(url).done(function (data) {
            modal.find('.modal-content').html(data);
            const form = modal.find('form');
            if (form.length && $.validator && $.validator.unobtrusive)
                $.validator.unobtrusive.parse(form);
        }).fail(function () {
            modal.find('.modal-content').html('<div class="modal-body text-danger">Error loading data.</div>');
        });
    });

    modal.on('submit', 'form', function (e) {
        e.preventDefault();
        const form = $(this);
        if ($.validator && $.validator.unobtrusive && form.data('validator') && !form.valid()) return;

        $.ajax({
            url: form.attr('action'),
            method: form.attr('method'),
            data: form.serialize(),
            success: function (response) {
                if (response.success) {
                    bootstrap.Modal.getOrCreateInstance(document.getElementById('userModal')).hide();
                    location.reload();
                } else {
                    modal.find('.modal-content').html(response);
                    const updatedForm = modal.find('form');
                    if (updatedForm.length) $.validator.unobtrusive.parse(updatedForm);
                }
            }
        });
    });
});
