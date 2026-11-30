export const PERMISSIONS = {
  Customers: {
    Read: 'Customers.Read',
    Write: 'Customers.Write',
  },
  Orders: {
    Read: 'Orders.Read',
    Write: 'Orders.Write',
  },
  Products: {
    Read: 'Products.Read',
    Write: 'Products.Write',
    AdjustStock: 'Products.AdjustStock',
  },
  Categories: {
    Read: 'Categories.Read',
    Write: 'Categories.Write',
  },
  Suppliers: {
    Read: 'Suppliers.Read',
    Write: 'Suppliers.Write',
  },
  PurchaseOrders: {
    Read: 'PurchaseOrders.Read',
    Write: 'PurchaseOrders.Write',
    Approve: 'PurchaseOrders.Approve',
    Receive: 'PurchaseOrders.Receive',
  },
  Invoices: {
    Read: 'Invoices.Read',
    Write: 'Invoices.Write',
    Send: 'Invoices.Send',
    Pay: 'Invoices.Pay',
  },
  Employees: {
    Read: 'Employees.Read',
    Write: 'Employees.Write',
  },
  Departments: {
    Read: 'Departments.Read',
    Write: 'Departments.Write',
  },
  Users: {
    Read: 'Users.Read',
    Write: 'Users.Write',
  },
  Roles: {
    Read: 'Roles.Read',
    Write: 'Roles.Write',
  },
  AuditLogs: {
    Read: 'AuditLogs.Read',
  },
  Reports: {
    Read: 'Reports.Read',
  },
  Webhooks: {
    Manage: 'Webhooks.Manage',
  },
} as const;
