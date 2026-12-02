document.addEventListener('DOMContentLoaded', function () {
    const inputs = document.querySelectorAll('input[type="text"][maxlength="1"]');
    const hiddenInput = document.querySelector('input[name="Input.TwoFactorCode"]');
    if (!inputs.length || !hiddenInput) return;

    function updateHiddenInput() {
        hiddenInput.value = Array.from(inputs).map(input => input.value).join('');
    }

    inputs.forEach((input, index) => {
        input.addEventListener('input', function () {
            if (this.value.length === 1 && index < inputs.length - 1) {
                inputs[index + 1].focus();
            }
            updateHiddenInput();
        });

        input.addEventListener('keydown', function (e) {
            if (e.key === 'Backspace' && this.value === '' && index > 0) {
                inputs[index - 1].focus();
            }
        });

        input.addEventListener('paste', function (e) {
            e.preventDefault();
            const pastedData = e.clipboardData.getData('text').slice(0, 6);
            for (let i = 0; i < pastedData.length && i < inputs.length; i++) {
                inputs[i].value = pastedData[i];
            }
            if (pastedData.length > 0 && pastedData.length < inputs.length) {
                inputs[pastedData.length].focus();
            }
            updateHiddenInput();
        });
    });
});
