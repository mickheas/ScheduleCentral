window.loadActionModal = function (url) {
    $('#actionModalContent').html(`
        <div class="modal-body text-center p-5">
            <div class="spinner-border text-primary" role="status"></div>
        </div>
    `);

    const myModal = new bootstrap.Modal(document.getElementById('actionModal'));
    myModal.show();

    $.get(url).done(function (data) {
        $('#actionModalContent').html(data);
        const form = $('#actionModalContent').find('form');
        if (form.length > 0 && $.validator && $.validator.unobtrusive) {
            $.validator.unobtrusive.parse(form);
        }
    }).fail(function () {
        $('#actionModalContent').html('<div class="modal-body text-danger p-5">Error loading content.</div>');
    });
};

$(document).on('submit', '#actionModal form', function (e) {
    e.preventDefault();
    const form = $(this);
    if (form.data('validator') && !form.valid()) return;

    $.ajax({
        url: form.attr('action'),
        method: form.attr('method'),
        data: form.serialize(),
        success: function (res) {
            if (res.success) {
                location.reload();
            } else {
                $('#actionModalContent').html(res);
                $.validator.unobtrusive.parse($('#actionModalContent form'));
            }
        }
    });
});
