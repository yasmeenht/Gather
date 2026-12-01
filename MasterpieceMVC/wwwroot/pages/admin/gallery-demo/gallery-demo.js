/* Submit a photo report here, then review it on the admin Reports page. */
const originalGalleryDemo = V.gallery;
V.gallery = function (...args) {
    return originalGalleryDemo(...args) + '<div class="wrap" style="padding:24px"><a class="btn" href="../reports/reports.html">Back to admin reports</a></div>';
};
