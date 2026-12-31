function announce(element: HTMLElement, newState: 'open' | 'closed') {
  element.dispatchEvent(Object.assign(new Event('toggle'), { newState }));
}

Element.prototype.scrollIntoView = () => {};
Element.prototype.getAnimations = () => [];
HTMLElement.prototype.showPopover = function () {
  this.style.display = 'block';
  announce(this, 'open');
};
HTMLElement.prototype.hidePopover = function () {
  this.style.display = '';
  announce(this, 'closed');
};
HTMLDialogElement.prototype.showModal = function () {
  this.open = true;
};
HTMLDialogElement.prototype.close = function () {
  this.open = false;
  this.dispatchEvent(new Event('close'));
};
