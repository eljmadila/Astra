/**
 * Account Settings - Account
 */

'use strict';

document.addEventListener('DOMContentLoaded', function (e) {
  (function () {
    const fileInput = document.querySelector('.account-file-input');
    const accountUserImage = document.getElementById('uploadedAvatar');
    const avatarInitials = document.getElementById('avatarInitials');

    if (fileInput && accountUserImage && avatarInitials) {
      fileInput.addEventListener('change', () => {
        if (fileInput.files[0]) {
          accountUserImage.hidden = false;
          accountUserImage.src = window.URL.createObjectURL(fileInput.files[0]);
        }
      });

      accountUserImage.addEventListener('load', () => {
        avatarInitials.hidden = true;
      });

      accountUserImage.addEventListener('error', () => {
        accountUserImage.hidden = true;
        avatarInitials.hidden = false;
      });
    }

    const countrySelect = document.getElementById('country');
    const phoneDialCode = document.getElementById('phoneDialCode');
    const phoneInput = document.getElementById('phoneNumber');

    if (countrySelect && phoneDialCode && phoneInput) {
      const syncDialCode = () => {
        const selected = countrySelect.options[countrySelect.selectedIndex];
        if (!selected) return;
        const dial = selected.getAttribute('data-dial');
        const placeholder = selected.getAttribute('data-placeholder');
        if (dial) phoneDialCode.textContent = dial;
        if (placeholder) phoneInput.placeholder = placeholder;
      };

      countrySelect.addEventListener('change', syncDialCode);
      syncDialCode();
    }
  })();
});
